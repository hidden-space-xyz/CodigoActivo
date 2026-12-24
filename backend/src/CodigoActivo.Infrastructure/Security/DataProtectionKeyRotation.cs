using System.Security.Cryptography;
using CodigoActivo.Infrastructure.Communication;
using CodigoActivo.Infrastructure.Database.Context;
using CodigoActivo.Infrastructure.DataHistory;
using CodigoActivo.Infrastructure.Diagnostics;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CodigoActivo.Infrastructure.Security;

/// <summary>
/// Makes sure at start that the database is encrypted under <c>DATA_PROTECTION_KEY</c>. When it is
/// still under <c>DATA_PROTECTION_KEY_PREVIOUS</c>, everything stored encrypted is encrypted again
/// under the new key in one transaction, so an interrupted rotation leaves the database under the
/// previous key and the next start repeats it. The previous key is used for nothing else: cookies,
/// tokens and one-time codes issued under it stop working.
/// </summary>
/// <param name="context">Database context used for persistence.</param>
/// <param name="provider">Data protection provider of the current key.</param>
/// <param name="previousKey">Key the database may still be encrypted under, if any.</param>
/// <param name="logger">Logger used to record operational diagnostics.</param>
public sealed class DataProtectionKeyRotation(
    CodigoActivoDbContext context,
    IDataProtectionProvider provider,
    PreviousDataProtectionKey previousKey,
    ILogger<DataProtectionKeyRotation> logger
)
{
    private const string CheckPurpose = "CodigoActivo.KeyCheck.v1";
    private const int BatchSize = 500;

    /// <summary>
    /// Records the current key in a new database, accepts a database already encrypted under it and
    /// rotates one encrypted under the previous key.
    /// </summary>
    /// <param name="ct">Cancellation token used to stop the asynchronous operation.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    /// <exception cref="InvalidOperationException">
    /// The database is encrypted under neither the current nor the previous key, or it has no check
    /// yet that tells whether the previous key is its own; nothing changes.
    /// </exception>
    public async Task ApplyAsync(CancellationToken ct = default)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(ct);
        var check = await context.DataProtectionKeyChecks.AsNoTracking().SingleOrDefaultAsync(ct);
        if (check is null)
        {
            if (previousKey.RootKey is not null)
            {
                throw new InvalidOperationException(
                    "The database does not tell yet which DATA_PROTECTION_KEY it is encrypted under. "
                        + "Start it once with its own key and an empty DATA_PROTECTION_KEY_PREVIOUS."
                );
            }

            context.DataProtectionKeyChecks.Add(
                new DataProtectionKeyCheck { Payload = NewCheckPayload() }
            );
            await context.SaveChangesAsync(ct);
        }
        else if (!Opens(provider, check))
        {
            await RotateAsync(check, ct);
        }

        await transaction.CommitAsync(ct);
        if (previousKey.RootKey is not null)
        {
            logger.PreviousDataProtectionKeyUnneeded();
        }
    }

    private async Task RotateAsync(DataProtectionKeyCheck check, CancellationToken ct)
    {
        using var previous = previousKey.RootKey is { } rootKey
            ? new RootKeyDataProtectionProvider(rootKey)
            : null;
        if (previous is null || !Opens(previous, check))
        {
            throw new InvalidOperationException(
                "The database is encrypted under another DATA_PROTECTION_KEY. Restore that key, or "
                    + "set it as DATA_PROTECTION_KEY_PREVIOUS to rotate to the configured one."
            );
        }

        var reencryption = new Reencryption(previous, provider);
        await ReencryptAuthenticatorsAsync(reencryption, ct);
        await ReencryptDataHistoryAsync(reencryption, ct);
        await ReencryptEmailOutboxAsync(reencryption, ct);
        await context.UserSessions.ExecuteDeleteAsync(ct);

        var payload = NewCheckPayload();
        await context.DataProtectionKeyChecks.ExecuteUpdateAsync(
            row => row.SetProperty(stored => stored.Payload, payload),
            ct
        );
        if (reencryption.Unreadable > 0)
        {
            logger.EncryptedValuesNotRotated(reencryption.Unreadable);
        }
    }

    private async Task ReencryptAuthenticatorsAsync(Reencryption reencryption, CancellationToken ct)
    {
        var accounts = await context
            .Users.Where(user =>
                user.Authenticator.Key != null || user.Authenticator.PendingKey != null
            )
            .Select(user => new
            {
                user.Id,
                user.Authenticator.Key,
                user.Authenticator.PendingKey,
            })
            .ToListAsync(ct);
        foreach (var account in accounts)
        {
            var key = reencryption.ApplyToText(account.Key, DataProtectionSecretProtector.Purpose);
            var pendingKey = reencryption.ApplyToText(
                account.PendingKey,
                DataProtectionSecretProtector.Purpose
            );
            await context
                .Users.Where(user => user.Id == account.Id)
                .ExecuteUpdateAsync(
                    row =>
                        row.SetProperty(user => user.Authenticator.Key, key)
                            .SetProperty(user => user.Authenticator.PendingKey, pendingKey),
                    ct
                );
        }
    }

    private async Task ReencryptDataHistoryAsync(Reencryption reencryption, CancellationToken ct)
    {
        var ids = await context.DataHistory.Select(entry => entry.Id).ToListAsync(ct);
        foreach (var batch in ids.Chunk(BatchSize))
        {
            var entries = await context
                .DataHistory.Where(entry => batch.Contains(entry.Id))
                .Select(entry => new { entry.Id, entry.Payload })
                .ToListAsync(ct);
            IReadOnlyList<Guid> entryIds = entries.Select(entry => entry.Id).ToArray();
            IReadOnlyList<byte[]> payloads = entries
                .Select(entry =>
                    reencryption.Apply(
                        entry.Payload,
                        DataHistoryProtector.Purpose,
                        DataHistoryProtector.EntryPurpose(entry.Id)
                    )
                )
                .ToArray();
            await context.Database.ExecuteSqlAsync(
                $"""
                UPDATE data_history AS entry
                SET payload = rotated.payload
                FROM unnest({entryIds}, {payloads}) AS rotated (id, payload)
                WHERE entry.id = rotated.id
                """,
                ct
            );
        }
    }

    private async Task ReencryptEmailOutboxAsync(Reencryption reencryption, CancellationToken ct)
    {
        var contentIds = await context
            .EmailOutboxContents.Select(content => content.Id)
            .ToListAsync(ct);
        foreach (var id in contentIds)
        {
            var row = context.EmailOutboxContents.Where(content => content.Id == id);
            var content = await row.AsNoTracking().SingleAsync(ct);
            var subject = reencryption.Apply(content.Subject, EmailOutboxProtector.Purpose);
            var html = reencryption.Apply(content.HtmlBody, EmailOutboxProtector.Purpose);
            var text = reencryption.Apply(content.TextBody, EmailOutboxProtector.Purpose);
            await row.ExecuteUpdateAsync(
                stored =>
                    stored
                        .SetProperty(c => c.Subject, subject)
                        .SetProperty(c => c.HtmlBody, html)
                        .SetProperty(c => c.TextBody, text),
                ct
            );
        }

        var partIds = await context.EmailOutboxContentParts.Select(part => part.Id).ToListAsync(ct);
        foreach (var id in partIds)
        {
            var row = context.EmailOutboxContentParts.Where(part => part.Id == id);
            var payload = reencryption.Apply(
                await row.Select(part => part.Payload).SingleAsync(ct),
                EmailOutboxProtector.Purpose
            );
            await row.ExecuteUpdateAsync(
                stored => stored.SetProperty(part => part.Payload, payload),
                ct
            );
        }
    }

    private byte[] NewCheckPayload()
    {
        return provider.CreateProtector(CheckPurpose).Protect([]);
    }

    private static bool Opens(IDataProtectionProvider candidate, DataProtectionKeyCheck check)
    {
        try
        {
            candidate.CreateProtector(CheckPurpose).Unprotect(check.Payload);
            return true;
        }
        catch (CryptographicException)
        {
            return false;
        }
    }

    /// <summary>
    /// Moves payloads from the previous key to the current one, each under the purposes it was
    /// protected for. A payload that does not open with the previous key, because it was altered or
    /// belongs to an older key, is kept as it is and counted.
    /// </summary>
    /// <param name="previous">Provider of the previous key.</param>
    /// <param name="current">Provider of the current key.</param>
    private sealed class Reencryption(
        IDataProtectionProvider previous,
        IDataProtectionProvider current
    )
    {
        public int Unreadable { get; private set; }

        public byte[] Apply(byte[] payload, params string[] purposes)
        {
            try
            {
                return current
                    .CreateProtector(purposes)
                    .Protect(previous.CreateProtector(purposes).Unprotect(payload));
            }
            catch (CryptographicException)
            {
                Unreadable++;
                return payload;
            }
        }

        public string? ApplyToText(string? payload, string purpose)
        {
            try
            {
                return payload is null
                    ? null
                    : current
                        .CreateProtector(purpose)
                        .Protect(previous.CreateProtector(purpose).Unprotect(payload));
            }
            catch (CryptographicException)
            {
                Unreadable++;
                return payload;
            }
        }
    }
}
