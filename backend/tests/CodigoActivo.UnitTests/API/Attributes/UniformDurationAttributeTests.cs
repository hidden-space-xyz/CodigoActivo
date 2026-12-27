using System.Diagnostics;
using AwesomeAssertions;
using CodigoActivo.API.Attributes;
using CodigoActivo.API.Security;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CodigoActivo.UnitTests.API.Attributes;

public sealed class UniformDurationAttributeTests
{
    private static readonly TimeSpan TimerPrecision = TimeSpan.FromMilliseconds(20);

    private static readonly UniformDurationOptions Options = new()
    {
        Minimum = TimeSpan.FromMilliseconds(200),
        PasswordHashingMinimum = TimeSpan.FromMilliseconds(500),
    };

    private static async Task<(TimeSpan Action, TimeSpan Start)> TimeAsync(
        int status,
        params object[] metadata
    )
    {
        using var services = new ServiceCollection().AddSingleton(Options).BuildServiceProvider();
        var response = new StartingResponseFeature();
        var http = new DefaultHttpContext { RequestServices = services };
        http.Features.Set<IHttpResponseFeature>(response);
        http.SetEndpoint(new Endpoint(null, new EndpointMetadataCollection(metadata), "test"));
        var action = new ActionContext(http, new RouteData(), new ActionDescriptor());

        var started = Stopwatch.GetTimestamp();
        new UniformDurationAttribute().OnActionExecuting(
            new ActionExecutingContext(
                action,
                [],
                new Dictionary<string, object?>(StringComparer.Ordinal),
                new object()
            )
        );
        var acted = Stopwatch.GetElapsedTime(started);
        http.Response.StatusCode = status;
        await response.StartAsync();
        return (acted, Stopwatch.GetElapsedTime(started));
    }

    [Fact]
    public async Task OnActionExecutingNoContentWaitsForTheMinimumOnlyWhenTheResponseStarts()
    {
        var (action, start) = await TimeAsync(StatusCodes.Status204NoContent);

        action.Should().BeLessThan(Options.Minimum);
        start.Should().BeGreaterThan(Options.Minimum - TimerPrecision);
    }

    [Fact]
    public async Task OnActionExecutingEndpointThatHashesAPasswordWaitsForItsOwnMinimum()
    {
        var (_, start) = await TimeAsync(
            StatusCodes.Status204NoContent,
            new PasswordHashingAttribute()
        );

        start.Should().BeGreaterThan(Options.PasswordHashingMinimum - TimerPrecision);
    }

    [Fact]
    public async Task OnActionExecutingAnyOtherStatusStartsAtOnce()
    {
        var (_, start) = await TimeAsync(StatusCodes.Status400BadRequest);

        start.Should().BeLessThan(Options.Minimum);
    }

    private sealed class StartingResponseFeature : HttpResponseFeature
    {
        private readonly Stack<(Func<object, Task> Callback, object State)> callbacks = [];

        public override void OnStarting(Func<object, Task> callback, object state)
        {
            callbacks.Push((callback, state));
        }

        public async Task StartAsync()
        {
            while (callbacks.TryPop(out var starting))
            {
                await starting.Callback(starting.State);
            }
        }
    }
}
