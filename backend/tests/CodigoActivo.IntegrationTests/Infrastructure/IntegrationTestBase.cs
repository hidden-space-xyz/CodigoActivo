using System.Net;
using System.Text.Json;
using CodigoActivo.API.Accounts.Contracts;
using CodigoActivo.Application.Accounts.Contracts;
using CodigoActivo.Application.Accounts.SecondFactor;
using CodigoActivo.Application.Users.Contracts;
using CodigoActivo.Domain.Files;
using CodigoActivo.Domain.TermsDocuments;
using CodigoActivo.Domain.Users;
using CodigoActivo.Infrastructure.DataHistory;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CodigoActivo.IntegrationTests.Infrastructure;

public abstract class IntegrationTestBase(CodigoActivoWebAppFactory factory)
    : IClassFixture<CodigoActivoWebAppFactory>,
        IAsyncLifetime
{
    protected CodigoActivoWebAppFactory Factory { get; } = factory;

    protected static CancellationToken Ct => TestCancellation.Ct;

    public async ValueTask InitializeAsync()
    {
        await Factory.ResetDatabaseAsync();
    }

    public virtual ValueTask DisposeAsync()
    {
        GC.SuppressFinalize(this);
        return ValueTask.CompletedTask;
    }

    protected HttpClient CreateClient()
    {
        return Factory.CreateClient();
    }

    protected Task<HttpClient> LoginAsync(TestCredentials credentials, bool keepSignedIn = false)
    {
        return LoginAsync(Factory, credentials, keepSignedIn);
    }

    /// <summary>
    /// Signs in completely: the password step followed by the emailed second factor, which every
    /// seeded user relies on. The login-code email is removed from the recorder afterwards so the
    /// test only sees the mail its own scenario produces.
    /// </summary>
    protected async Task<HttpClient> LoginAsync(
        WebApplicationFactory<Program> host,
        TestCredentials credentials,
        bool keepSignedIn = false
    )
    {
        var client = host.CreateClient();
        await PassPasswordStepAsync(client, credentials, keepSignedIn);
        var code = Factory.EmailSender.LastLoginCodeSentTo(credentials.Identifier);
        await CompleteTwoFactorAsync(client, code);
        Factory.EmailSender.ForgetLoginCodes();
        return client;
    }

    /// <summary>
    /// Runs only the password step, leaving the client with a pending second-factor challenge that
    /// remembers whether the session must outlive the browser.
    /// </summary>
    protected static async Task<LoginChallengeResponse> PassPasswordStepAsync(
        HttpClient client,
        TestCredentials credentials,
        bool keepSignedIn = false
    )
    {
        using var response = await client.PostJsonAsync(
            "/api/auth/login",
            new LoginRequest(credentials.Identifier, credentials.Password, keepSignedIn),
            Ct
        );
        if (response.StatusCode is not HttpStatusCode.OK)
        {
            var status = $"{response.StatusCode:D}";
            throw new InvalidOperationException(
                $"Test login failed for '{credentials.Identifier}' with status {status}."
            );
        }

        return (await response.ReadJsonAsync<LoginChallengeResponse>(Ct))!;
    }

    /// <summary>
    /// Presents the second factor for the pending challenge of the client.
    /// </summary>
    protected static async Task<UserResponse> CompleteTwoFactorAsync(HttpClient client, string code)
    {
        using var response = await client.PostJsonAsync(
            "/api/auth/login/two-factor",
            new TwoFactorLoginRequest(code),
            Ct
        );
        if (response.StatusCode is not HttpStatusCode.OK)
        {
            var status = $"{response.StatusCode:D}";
            throw new InvalidOperationException(
                $"Test second-factor step failed with status {status}."
            );
        }

        return (await response.ReadJsonAsync<UserResponse>(Ct))!;
    }

    protected async Task<string> PermissionCodeAsync(
        HttpClient client,
        string address = TestSeedData.AdminEmail
    )
    {
        using var requested = await client.PostJsonAsync(
            "/api/me/confirmation-code",
            new ConfirmationCodeRequest(
                TestSeedData.Password,
                ConfirmationCodePurpose.PermissionGrant
            ),
            Ct
        );
        requested.EnsureSuccessStatusCode();
        var code = Factory.EmailSender.LastLoginCodeSentTo(address);
        Factory.EmailSender.ForgetLoginCodes();
        return code;
    }

    protected Task<HttpClient> LoginAsAdminAsync()
    {
        return LoginAsync(TestSeedData.AdminCredentials);
    }

    protected Task<HttpClient> LoginAsMemberAsync()
    {
        return LoginAsync(TestSeedData.MemberCredentials);
    }

    protected async Task<Guid> SeedThumbnailAsync()
    {
        var id = Guid.NewGuid();
        await Factory.SeedAsync(db =>
        {
            db.Files.Add(
                TestEntities.New<StoredFile>(
                    new
                    {
                        Id = id,
                        UploadedAt = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero),
                    }
                )
            );
            return Task.CompletedTask;
        });
        return id;
    }

    protected async Task<Guid> SeedTermsDocumentAsync(string? name = null)
    {
        var id = Guid.NewGuid();
        await Factory.SeedAsync(db =>
        {
            db.TermsDocuments.Add(
                TestEntities.New<TermsDocument>(
                    new { Id = id, Name = name ?? Guid.NewGuid().ToString("N") }
                )
            );
            return Task.CompletedTask;
        });
        return id;
    }

    protected async Task<
        List<(DataHistoryEntry Entry, DataHistoryRecord Record)>
    > DataHistoryAsync()
    {
        var protector = Factory.Services.GetRequiredService<DataHistoryProtector>();
        var entries = await Factory.QueryAsync(db =>
            db.DataHistory.AsNoTracking().OrderBy(entry => entry.Id).ToListAsync(Ct)
        );
        return [.. entries.Select(entry => (entry, protector.Unprotect(entry.Id, entry.Payload)))];
    }

    protected async Task<List<(Guid UserId, string? Command, Guid? ActorId)>> ErasedUsersAsync()
    {
        return
        [
            .. (await DataHistoryAsync())
                .Where(item =>
                    item.Entry.Entity == nameof(User)
                    && item.Record.Operation is DataHistoryOperation.Deleted
                )
                .Select(item =>
                    (
                        ((JsonElement)item.Record.Values[nameof(User.Id)]!).GetGuid(),
                        item.Record.Command,
                        item.Record.ActorId
                    )
                ),
        ];
    }

    protected Task<T?> FindAsync<T>(Guid id)
        where T : class
    {
        return Factory.QueryAsync(db =>
        {
            var keyType = db
                .Model.FindEntityType(typeof(T))!
                .FindPrimaryKey()!
                .Properties[0]
                .ClrType;
            var key = keyType == typeof(Guid) ? id : Activator.CreateInstance(keyType, id)!;
            return db.Set<T>().FindAsync([key], Ct).AsTask();
        });
    }
}
