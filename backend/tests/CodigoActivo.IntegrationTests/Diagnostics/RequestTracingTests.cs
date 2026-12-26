using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using AwesomeAssertions;
using CodigoActivo.IntegrationTests.Infrastructure;
using Xunit;

namespace CodigoActivo.IntegrationTests.Diagnostics;

public sealed class RequestTracingTests(CodigoActivoWebAppFactory factory)
    : IntegrationTestBase(factory)
{
    [Fact]
    public async Task RequestActivitiesCarryNoDataOfTheRequest()
    {
        var tags = new ConcurrentBag<string>();
        var requests = 0;
        var client = CreateClient();
        using var listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == "Microsoft.AspNetCore",
            ActivityStarted = activity =>
            {
                Interlocked.Increment(ref requests);
                foreach (var tag in activity.TagObjects)
                {
                    tags.Add(tag.Key);
                }
            },
        };
        ActivitySource.AddActivityListener(listener);

        using var response = await client.GetAsync(TestUri.Rel("/api/news?search=private"), Ct);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        requests.Should().BePositive();
        tags.Should().BeEmpty();
    }
}
