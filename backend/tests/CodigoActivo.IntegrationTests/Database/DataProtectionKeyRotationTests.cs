using System.Data.Common;
using System.Security.Cryptography;
using AwesomeAssertions;
using CodigoActivo.Application.Abstractions.Email;
using CodigoActivo.Domain.Users;
using CodigoActivo.Infrastructure.Communication;
using CodigoActivo.Infrastructure.Database.Context;
using CodigoActivo.Infrastructure.DataHistory;
using CodigoActivo.Infrastructure.Security;
using CodigoActivo.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Testing;
using Xunit;

namespace CodigoActivo.IntegrationTests.Database;

public sealed class DataProtectionKeyRotationTests(CodigoActivoWebAppFactory factory)
    : IntegrationTestBase(factory)
{
    private const int HistoryEntries = 501;

    private static readonly UserId MemberId = UserId.From(TestSeedData.Users.MemberId);
    private static readonly UserId AdminId = UserId.From(TestSeedData.Users.AdminId);
    private static readonly byte[] Attachment = "contenido"u8.ToArray();

    private readonly DataProtectionRootKey oldKey = DataProtectionRootKeys.Random();
    private readonly DataProtectionRootKey newKey = DataProtectionRootKeys.Random();
    private readonly string secret = new TotpService().GenerateSecret();
    private readonly string pendingSecret = new TotpService().GenerateSecret();
    private readonly FakeLogger<DataProtectionKeyRotation> logger = new();

    private IEnumerable<string?> LoggedEvents =>
        logger.Collector.GetSnapshot().Select(entry => entry.Id.Name);

    private async Task ApplyAsync(
        DataProtectionRootKey key,
        DataProtectionRootKey? previous = null,
        params IInterceptor[] interceptors
    )
    {
        var options = new DbContextOptionsBuilder<CodigoActivoDbContext>();
        options.UseWriteDatabase(Factory.Database.ConnectionString).AddInterceptors(interceptors);
        await using var db = new CodigoActivoDbContext(options.Options);
        using var provider = new RootKeyDataProtectionProvider(key);
        await new DataProtectionKeyRotation(
            db,
            provider,
            new PreviousDataProtectionKey(previous),
            logger
        ).ApplyAsync(Ct);
    }

    private async Task StartNewDatabaseAsync()
    {
        await Factory.QueryAsync(db => db.DataProtectionKeyChecks.ExecuteDeleteAsync(Ct));
        await ApplyAsync(oldKey);
    }

    private DataHistoryEntry HistoryEntry(DataHistoryProtector protector, int index)
    {
        var id = Guid.CreateVersion7();
        var entity = $"Entity{index}";
        return new DataHistoryEntry
        {
            Id = id,
            Entity = entity,
            OccurredAt = Factory.Clock.UtcNow,
            SubjectIds = [MemberId.Value],
            Payload = protector.Protect(
                id,
                new DataHistoryRecord(
                    DataHistoryOperation.Modified,
                    null,
                    entity,
                    new Dictionary<string, object?>()
                )
            ),
        };
    }

    private async Task StoreEverythingUnderAsync(DataProtectionRootKey key)
    {
        using var provider = new RootKeyDataProtectionProvider(key);
        var secrets = provider.CreateProtector(DataProtectionSecretProtector.Purpose);
        var history = new DataHistoryProtector(provider);
        await using var db = Factory.Database.CreateContext();
        db.DataHistory.AddRange(
            Enumerable.Range(0, HistoryEntries).Select(index => HistoryEntry(history, index))
        );
        db.EmailOutboxContents.Add(
            new EmailOutboxProtector(provider).ToContent(
                new EmailBatch(
                    EmailKind.Manual,
                    "Asamblea",
                    "<p>Hola</p>",
                    "Hola",
                    [new EmailRecipient("ana@codigoactivo.test", "Ana")],
                    [new EmailAttachment("acta.pdf", "application/pdf", Attachment)]
                ),
                Factory.Clock.UtcNow
            )
        );
        db.UserSessions.Add(
            UserSession.Start(MemberId, Factory.Clock.UtcNow, TimeSpan.FromDays(30))
        );
        Persisted.Overwrite(
            await db.Users.SingleAsync(user => user.Id == MemberId, Ct),
            new
            {
                Authenticator = new Authenticator(
                    secrets.Protect(secret),
                    7,
                    secrets.Protect(pendingSecret),
                    Factory.Clock.UtcNow
                ),
            }
        );
        Persisted.Overwrite(
            await db.Users.SingleAsync(user => user.Id == AdminId, Ct),
            new { Authenticator = new Authenticator(secrets.Protect(secret), 9, null, null) }
        );
        await db.SaveChangesAsync(Ct);
    }

    private async Task ReadEverythingUnderAsync(DataProtectionRootKey key)
    {
        using var provider = new RootKeyDataProtectionProvider(key);
        var secrets = provider.CreateProtector(DataProtectionSecretProtector.Purpose);
        await using var db = Factory.Database.CreateContext();

        var member = await db.Users.AsNoTracking().SingleAsync(user => user.Id == MemberId, Ct);
        secrets.Unprotect(member.Authenticator.Key!).Should().Be(secret);
        secrets.Unprotect(member.Authenticator.PendingKey!).Should().Be(pendingSecret);
        member.Authenticator.LastUsedStep.Should().Be(7);
        var admin = await db.Users.AsNoTracking().SingleAsync(user => user.Id == AdminId, Ct);
        secrets.Unprotect(admin.Authenticator.Key!).Should().Be(secret);
        admin.Authenticator.PendingKey.Should().BeNull();

        var history = new DataHistoryProtector(provider);
        var entries = await db.DataHistory.AsNoTracking().ToListAsync(Ct);
        entries
            .Select(entry => history.Unprotect(entry.Id, entry.Payload).Command)
            .Should()
            .Equal(entries.Select(entry => entry.Entity))
            .And.HaveCount(HistoryEntries);

        var content = await db
            .EmailOutboxContents.AsNoTracking()
            .Include(stored => stored.Parts)
            .SingleAsync(Ct);
        var email = new EmailOutboxProtector(provider).Unprotect(content);
        (email.Subject, email.HtmlBody, email.TextBody)
            .Should()
            .Be(("Asamblea", "<p>Hola</p>", "Hola"));
        email.Attachments.Should().ContainSingle().Which.Content.Should().Equal(Attachment);
    }

    [Fact]
    public async Task ApplyAsyncSameKeyOnEveryStartIsAccepted()
    {
        await StartNewDatabaseAsync();

        var restart = () => ApplyAsync(oldKey);

        await restart.Should().NotThrowAsync();
        LoggedEvents.Should().BeEmpty();
    }

    [Fact]
    public async Task ApplyAsyncPreviousKeyReencryptsEverythingStoredAndClosesTheSessions()
    {
        await StartNewDatabaseAsync();
        await StoreEverythingUnderAsync(oldKey);

        await ApplyAsync(newKey, oldKey);

        await ReadEverythingUnderAsync(newKey);
        var readWithTheOldKey = () => ReadEverythingUnderAsync(oldKey);
        await readWithTheOldKey.Should().ThrowAsync<CryptographicException>();
        (await Factory.QueryAsync(db => db.UserSessions.AnyAsync(Ct))).Should().BeFalse();
        LoggedEvents.Should().Equal("PreviousDataProtectionKeyUnneeded");
    }

    [Fact]
    public async Task ApplyAsyncInterruptedRotationKeepsThePreviousKeyAndTheNextStartCompletesIt()
    {
        await StartNewDatabaseAsync();
        await StoreEverythingUnderAsync(oldKey);

        var interrupted = () => ApplyAsync(newKey, oldKey, new SessionDeletionFailure());

        await interrupted.Should().ThrowAsync<IOException>();
        await ReadEverythingUnderAsync(oldKey);
        await ApplyAsync(newKey, oldKey);
        await ReadEverythingUnderAsync(newKey);
    }

    [Fact]
    public async Task ApplyAsyncAfterARotationNeedsOnlyTheNewKey()
    {
        await StartNewDatabaseAsync();
        await ApplyAsync(newKey, oldKey);

        var withTheNewKey = () => ApplyAsync(newKey);
        var withTheOldKey = () => ApplyAsync(oldKey);

        await withTheNewKey.Should().NotThrowAsync();
        await withTheOldKey.Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public async Task ApplyAsyncPreviousKeyLeftConfiguredKeepsTheDataAndWarnsAgain()
    {
        await StartNewDatabaseAsync();
        await StoreEverythingUnderAsync(oldKey);
        await ApplyAsync(newKey, oldKey);
        logger.Collector.Clear();

        await ApplyAsync(newKey, oldKey);

        await ReadEverythingUnderAsync(newKey);
        LoggedEvents.Should().Equal("PreviousDataProtectionKeyUnneeded");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ApplyAsyncDatabaseUnderAnUnknownKeyIsRefusedAndKept(bool wrongPrevious)
    {
        await StartNewDatabaseAsync();
        await StoreEverythingUnderAsync(oldKey);

        var act = () => ApplyAsync(newKey, wrongPrevious ? DataProtectionRootKeys.Random() : null);

        await act.Should()
            .ThrowAsync<InvalidOperationException>()
            .WithMessage("*DATA_PROTECTION_KEY*DATA_PROTECTION_KEY_PREVIOUS*");
        await ReadEverythingUnderAsync(oldKey);
        (await Factory.QueryAsync(db => db.UserSessions.CountAsync(Ct))).Should().Be(1);
    }

    [Fact]
    public async Task ApplyAsyncPreviousKeyInADatabaseWithoutCheckIsRefused()
    {
        await Factory.QueryAsync(db => db.DataProtectionKeyChecks.ExecuteDeleteAsync(Ct));

        var act = () => ApplyAsync(newKey, oldKey);

        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("*Start it once*");
        (await Factory.QueryAsync(db => db.DataProtectionKeyChecks.AnyAsync(Ct)))
            .Should()
            .BeFalse();
    }

    [Fact]
    public async Task ApplyAsyncValuesThePreviousKeyCannotReadAreKeptAndCounted()
    {
        var unknownKey = DataProtectionRootKeys.Random();
        await StartNewDatabaseAsync();
        await StoreEverythingUnderAsync(unknownKey);

        await ApplyAsync(newKey, oldKey);

        await ReadEverythingUnderAsync(unknownKey);
        LoggedEvents
            .Should()
            .Equal("EncryptedValuesNotRotated", "PreviousDataProtectionKeyUnneeded");
        logger.Collector.GetSnapshot()[0].Message.Should().StartWith("508 stored values");
    }

    private sealed class SessionDeletionFailure : DbCommandInterceptor
    {
        public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default
        )
        {
            return command.CommandText.StartsWith(
                "DELETE FROM user_sessions",
                StringComparison.Ordinal
            )
                ? throw new IOException()
                : ValueTask.FromResult(result);
        }
    }
}
