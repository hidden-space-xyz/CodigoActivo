using System.Diagnostics;
using CodigoActivo.API.Security;
using Microsoft.AspNetCore.Mvc.Filters;

namespace CodigoActivo.API.Attributes;

/// <summary>
/// Marks an action that answers 204 alike whether an email has an account but works longer in some
/// cases, so its duration does not tell either: the 204 never leaves before the minimum of
/// <see cref="UniformDurationOptions"/>. The time counts from the start of the action, so neither a
/// slow body nor a wait for a permit uses it up, and the wait happens when the response starts,
/// once the request has given back its rate limiter permits.
/// </summary>
[AttributeUsage(AttributeTargets.Method, Inherited = false)]
public sealed class UniformDurationAttribute : ActionFilterAttribute
{
    /// <summary>
    /// Makes the response of the action wait for what is left of the minimum.
    /// </summary>
    /// <param name="context">Context of the action about to run.</param>
    public override void OnActionExecuting(ActionExecutingContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var started = Stopwatch.GetTimestamp();
        var http = context.HttpContext;
        var options = http.RequestServices.GetRequiredService<UniformDurationOptions>();
        var minimum = http.GetEndpoint()?.Metadata.GetMetadata<PasswordHashingAttribute>() is null
            ? options.Minimum
            : options.PasswordHashingMinimum;
        http.Response.OnStarting(() =>
        {
            var left = minimum - Stopwatch.GetElapsedTime(started);
            return
                http.Response.StatusCode is StatusCodes.Status204NoContent && left > TimeSpan.Zero
                ? Task.Delay(left)
                : Task.CompletedTask;
        });
    }
}
