using System.Threading.RateLimiting;
using CodigoActivo.API.Extensions;
using CodigoActivo.Domain.Users;
using Microsoft.AspNetCore.RateLimiting;

namespace CodigoActivo.API.Security;

/// <summary>
/// Creates application-aware request limiters partitioned by authenticated user or client IP. A
/// budget that refuses a request asks the client to wait until its sliding window returns a permit.
/// </summary>
public static class ClientRequestRateLimiter
{
    /// <summary>
    /// Creates the global per-client limiter used by all API endpoints.
    /// </summary>
    /// <param name="authenticatedPermitLimit">
    /// Requests allowed per authenticated user and window.
    /// </param>
    /// <param name="anonymousPermitLimit">Requests allowed per anonymous IP and window.</param>
    /// <returns>The configured partitioned limiter.</returns>
    public static PartitionedRateLimiter<HttpContext> CreateGlobal(
        int authenticatedPermitLimit,
        int anonymousPermitLimit
    )
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(authenticatedPermitLimit, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(anonymousPermitLimit, 1);

        return PartitionedRateLimiter.Create<HttpContext, string>(context =>
        {
            var userId = context.User.GetUserId();
            var key = userId is null ? IpKey(context) : $"user:{userId.Value:N}";
            var permitLimit = userId is null ? anonymousPermitLimit : authenticatedPermitLimit;

            return SlidingWindow(key, permitLimit);
        });
    }

    /// <summary>
    /// Creates a process-wide concurrency limiter for API requests. Endpoints marked with
    /// <see cref="PasswordHashingAttribute"/> stay out of it: they have a pool of their own, and a
    /// request holding one of its few permits must not also wait behind the rest of the traffic.
    /// </summary>
    /// <param name="permitLimit">Requests allowed to execute concurrently.</param>
    /// <param name="queueLimit">Requests allowed to wait for execution capacity.</param>
    /// <returns>The configured partitioned limiter.</returns>
    public static PartitionedRateLimiter<HttpContext> CreateConcurrency(
        int permitLimit,
        int queueLimit
    )
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(permitLimit, 1);
        ArgumentOutOfRangeException.ThrowIfNegative(queueLimit);

        return PartitionedRateLimiter.Create<HttpContext, string>(context =>
            context.GetEndpoint()?.Metadata.GetMetadata<PasswordHashingAttribute>() is not null
                ? RateLimitPartition.GetNoLimiter(nameof(PasswordHashingAttribute))
                : RateLimitPartition.GetConcurrencyLimiter("api", _ => new ConcurrencyLimiterOptions
                {
                    PermitLimit = permitLimit,
                    QueueLimit = queueLimit,
                    QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                })
        );
    }

    /// <summary>
    /// Creates the per-user budget of a named policy for comparatively expensive endpoints, counted
    /// only on the endpoints that use the policy; a request without a signed-in user is counted by
    /// its IP.
    /// </summary>
    /// <param name="policyName">Policy whose endpoints share the budget.</param>
    /// <param name="permitLimit">Requests allowed per user and window.</param>
    /// <returns>The configured partitioned limiter.</returns>
    public static PartitionedRateLimiter<HttpContext> CreateAuthenticatedPolicy(
        string policyName,
        int permitLimit
    )
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(permitLimit, 1);

        return ForPolicy(policyName, context =>
            SlidingWindow(
                context.User.GetUserId() is { } userId ? $"user:{userId:N}" : IpKey(context),
                permitLimit
            )
        );
    }

    /// <summary>
    /// Creates the per-IP budget of a named policy, counted only on the endpoints that use the
    /// policy, which counts the requests of one address whether or not they come from a signed-in
    /// user.
    /// </summary>
    /// <param name="policyName">Policy whose endpoints share the budget.</param>
    /// <param name="permitLimit">Requests allowed per IP and window.</param>
    /// <returns>The configured partitioned limiter.</returns>
    public static PartitionedRateLimiter<HttpContext> CreateIpPolicy(
        string policyName,
        int permitLimit
    )
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(permitLimit, 1);

        return ForPolicy(policyName, context => SlidingWindow(IpKey(context), permitLimit));
    }

    /// <summary>
    /// Creates the daily budget of the endpoints marked <see cref="LastingWriteAttribute"/>, one per
    /// account without a staff role. Permits return hour by hour.
    /// </summary>
    /// <param name="permitLimit">Requests allowed per account in 24 hours.</param>
    /// <returns>The partitioned limiter.</returns>
    public static PartitionedRateLimiter<HttpContext> CreateLastingWrites(int permitLimit)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(permitLimit, 1);

        return PartitionedRateLimiter.Create<HttpContext, string>(context =>
            context.GetEndpoint()?.Metadata.GetMetadata<LastingWriteAttribute>() is not null
            && context.User.GetUserId() is { } userId
            && !context.User.HasStaffRole(StaffRole.Editor)
                ? RateLimitPartition.GetSlidingWindowLimiter(
                    $"user:{userId:N}",
                    _ => new SlidingWindowRateLimiterOptions
                    {
                        PermitLimit = permitLimit,
                        Window = TimeSpan.FromDays(1),
                        SegmentsPerWindow = 24,
                        QueueLimit = 0,
                        AutoReplenishment = true,
                    }
                )
                : RateLimitPartition.GetNoLimiter("unlimited")
        );
    }

    private static PartitionedRateLimiter<HttpContext> ForPolicy(
        string policyName,
        Func<HttpContext, RateLimitPartition<string>> partition
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(policyName);

        return PartitionedRateLimiter.Create<HttpContext, string>(context =>
            string.Equals(
                context
                    .GetEndpoint()
                    ?.Metadata.GetMetadata<EnableRateLimitingAttribute>()
                    ?.PolicyName,
                policyName,
                StringComparison.Ordinal
            )
                ? partition(context)
                : RateLimitPartition.GetNoLimiter("unlimited")
        );
    }

    private static string IpKey(HttpContext context)
    {
        return $"ip:{context.Connection.RemoteIpAddress?.ToString() ?? "unknown"}";
    }

    private static RateLimitPartition<string> SlidingWindow(string key, int permitLimit)
    {
        return RateLimitPartition.GetSlidingWindowLimiter(
            key,
            _ => new SlidingWindowRateLimiterOptions
            {
                PermitLimit = permitLimit,
                Window = TimeSpan.FromMinutes(1),
                SegmentsPerWindow = 6,
                QueueLimit = 0,
                AutoReplenishment = true,
            }
        );
    }
}
