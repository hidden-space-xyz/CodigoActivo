using System.Threading.RateLimiting;

namespace CodigoActivo.API.Security;

/// <summary>
/// Bounds how many refused accesses of one account reach the audit log, so an account that repeats
/// them cannot fill it. The refusals themselves are answered alike.
/// </summary>
public sealed class AccessDeniedThrottle : IDisposable
{
    private const int EntriesPerMinute = 10;

    private readonly PartitionedRateLimiter<Guid> limiter = PartitionedRateLimiter.Create<
        Guid,
        Guid
    >(accountId =>
        RateLimitPartition.GetFixedWindowLimiter(accountId, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = EntriesPerMinute,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0,
        })
    );

    /// <summary>
    /// Counts a refused access of an account.
    /// </summary>
    /// <param name="accountId">Account that was refused.</param>
    /// <returns><see langword="true"/> when the refusal is to be recorded.</returns>
    public bool TryEnter(Guid accountId)
    {
        using var lease = limiter.AttemptAcquire(accountId);
        return lease.IsAcquired;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        limiter.Dispose();
    }
}
