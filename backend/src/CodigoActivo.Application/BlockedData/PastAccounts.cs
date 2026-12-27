using System.Text.Json;
using CodigoActivo.Domain.Users;

namespace CodigoActivo.Application.BlockedData;

/// <summary>
/// What a search needs of the past states the accounts had before each change or their erasure. The
/// states are read one after another and only the last one of each account is kept, since an
/// account can have any number of them.
/// </summary>
internal sealed class PastAccounts
{
    private readonly Dictionary<Guid, Account> accounts = [];

    private PastAccounts() { }

    /// <summary>
    /// Gathers the past states of the accounts from their history entries.
    /// </summary>
    /// <param name="entries">History entries of the accounts, oldest first.</param>
    /// <param name="criteria">
    /// What the accounts are looked up by, or <see langword="null"/> when none is.
    /// </param>
    /// <param name="ct">Cancellation token used to stop the asynchronous operation.</param>
    /// <returns>A task whose result contains the past of the accounts.</returns>
    public static async Task<PastAccounts> FromAsync(
        IAsyncEnumerable<DataHistoryItem> entries,
        AccountCriteria? criteria,
        CancellationToken ct
    )
    {
        var past = new PastAccounts();
        await foreach (var entry in entries.WithCancellation(ct))
        {
            if (
                entry.Content is not { } content
                || !Guid.TryParse(AccountCriteria.Text(content.Values, nameof(User.Id)), out var id)
            )
            {
                continue;
            }

            if (!past.accounts.TryGetValue(id, out var account))
            {
                account = new Account();
                past.accounts[id] = account;
            }

            account.Last = content.Values;
            account.Matches |= criteria?.Matches(content.Values) is true;
            if (
                Guid.TryParse(
                    AccountCriteria.Text(content.Values, nameof(User.ParentId)),
                    out var guardian
                )
            )
            {
                account.Guardians.Add(guardian);
            }

            if (content.Operation == "Deleted")
            {
                account.ErasedAt = entry.OccurredAt;
            }
        }

        return past;
    }

    /// <summary>
    /// Lists the accounts with a past state that matches the criteria.
    /// </summary>
    /// <returns>The identifiers of the accounts.</returns>
    public IEnumerable<Guid> Matching()
    {
        return accounts.Where(account => account.Value.Matches).Select(account => account.Key);
    }

    /// <summary>
    /// Lists the accounts that once had one of some guardians.
    /// </summary>
    /// <param name="guardianIds">Identifiers of the guardians.</param>
    /// <returns>The identifiers of the minors.</returns>
    public IEnumerable<Guid> DependentsOf(IReadOnlySet<Guid> guardianIds)
    {
        return accounts
            .Where(account => account.Value.Guardians.Overlaps(guardianIds))
            .Select(account => account.Key);
    }

    /// <summary>
    /// Gets the last known state of an account and when it was erased.
    /// </summary>
    /// <param name="id">Identifier of the account.</param>
    /// <param name="state">Last known state.</param>
    /// <param name="erasedAt">When it was erased, if it was.</param>
    /// <returns><see langword="true"/> when the history knows the account.</returns>
    public bool TryGetLast(
        Guid id,
        out IReadOnlyDictionary<string, JsonElement> state,
        out DateTimeOffset? erasedAt
    )
    {
        if (accounts.TryGetValue(id, out var account))
        {
            state = account.Last;
            erasedAt = account.ErasedAt;
            return true;
        }

        state = new Dictionary<string, JsonElement>();
        erasedAt = null;
        return false;
    }

    private sealed class Account
    {
        public IReadOnlyDictionary<string, JsonElement> Last { get; set; } =
            new Dictionary<string, JsonElement>();

        public bool Matches { get; set; }

        public HashSet<Guid> Guardians { get; } = [];

        public DateTimeOffset? ErasedAt { get; set; }
    }
}
