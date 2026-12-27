using System.Net;
using System.Security.Claims;
using System.Threading.RateLimiting;
using AwesomeAssertions;
using CodigoActivo.API.Extensions;
using CodigoActivo.API.Security;
using CodigoActivo.Domain.Users;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;
using Xunit;

namespace CodigoActivo.UnitTests.API.Security;

public sealed class ClientRequestRateLimiterTests
{
    [Fact]
    public void AuthenticatedUsersHaveIndependentBudgetsBehindOneIp()
    {
        using var sut = ClientRequestRateLimiter.CreateGlobal(1, 1);
        var firstUser = NewContext(IPAddress.Loopback, Guid.NewGuid());
        var secondUser = NewContext(IPAddress.Loopback, Guid.NewGuid());

        using var first = sut.AttemptAcquire(firstUser);
        using var firstRejected = sut.AttemptAcquire(firstUser);
        using var second = sut.AttemptAcquire(secondUser);

        first.IsAcquired.Should().BeTrue();
        firstRejected.IsAcquired.Should().BeFalse();
        second.IsAcquired.Should().BeTrue();
    }

    [Fact]
    public void AnonymousRequestsShareTheBudgetForTheirIp()
    {
        using var sut = ClientRequestRateLimiter.CreateGlobal(10, 1);
        var first = NewContext(IPAddress.Loopback);
        var sameIp = NewContext(IPAddress.Loopback);
        var otherIp = NewContext(IPAddress.Parse("192.0.2.10"));

        using var accepted = sut.AttemptAcquire(first);
        using var rejected = sut.AttemptAcquire(sameIp);
        using var independent = sut.AttemptAcquire(otherIp);

        accepted.IsAcquired.Should().BeTrue();
        rejected.IsAcquired.Should().BeFalse();
        independent.IsAcquired.Should().BeTrue();
    }

    [Fact]
    public void IpPolicySharesTheBudgetOfAnIpAcrossUsers()
    {
        using var sut = ClientRequestRateLimiter.CreateIpPolicy(SecurityPolicies.Credentials, 1);
        var firstUser = NewContext(
            IPAddress.Loopback,
            Guid.NewGuid(),
            SecurityPolicies.Credentials
        );
        var secondUser = NewContext(
            IPAddress.Loopback,
            Guid.NewGuid(),
            SecurityPolicies.Credentials
        );
        var otherIp = NewContext(
            IPAddress.Parse("192.0.2.10"),
            Guid.NewGuid(),
            SecurityPolicies.Credentials
        );

        using var accepted = sut.AttemptAcquire(firstUser);
        using var rejected = sut.AttemptAcquire(secondUser);
        using var independent = sut.AttemptAcquire(otherIp);

        accepted.IsAcquired.Should().BeTrue();
        rejected.IsAcquired.Should().BeFalse();
        independent.IsAcquired.Should().BeTrue();
    }

    [Fact]
    public void AuthenticatedPolicyCountsOnlyTheEndpointsOfThePolicy()
    {
        using var sut = ClientRequestRateLimiter.CreateAuthenticatedPolicy(
            SecurityPolicies.Reports,
            1
        );
        var userId = Guid.NewGuid();

        using var report = sut.AttemptAcquire(
            NewContext(IPAddress.Loopback, userId, SecurityPolicies.Reports)
        );
        using var rejected = sut.AttemptAcquire(
            NewContext(IPAddress.Loopback, userId, SecurityPolicies.Reports)
        );
        using var otherPolicy = sut.AttemptAcquire(
            NewContext(IPAddress.Loopback, userId, SecurityPolicies.FileUploads)
        );
        using var withoutPolicy = sut.AttemptAcquire(NewContext(IPAddress.Loopback, userId));

        report.IsAcquired.Should().BeTrue();
        rejected.IsAcquired.Should().BeFalse();
        otherPolicy.IsAcquired.Should().BeTrue();
        withoutPolicy.IsAcquired.Should().BeTrue();
    }

    [Fact]
    public void ApiConcurrencyIsBoundedAcrossClients()
    {
        using var sut = ClientRequestRateLimiter.CreateConcurrency(2, 0);

        using var first = sut.AttemptAcquire(NewContext(IPAddress.Loopback));
        using var second = sut.AttemptAcquire(NewContext(IPAddress.Parse("192.0.2.10")));
        using var rejected = sut.AttemptAcquire(NewContext(IPAddress.Parse("192.0.2.11")));

        first.IsAcquired.Should().BeTrue();
        second.IsAcquired.Should().BeTrue();
        rejected.IsAcquired.Should().BeFalse();
    }

    [Fact]
    public void BudgetRefusalsAskToWaitUntilAPermitReturns()
    {
        using var global = ClientRequestRateLimiter.CreateGlobal(1, 1);
        using var policy = ClientRequestRateLimiter.CreateAuthenticatedPolicy(
            SecurityPolicies.Reports,
            1
        );
        using var concurrency = ClientRequestRateLimiter.CreateConcurrency(1, 0);
        var request = NewContext(IPAddress.Loopback, Guid.NewGuid(), SecurityPolicies.Reports);

        using var globalAccepted = global.AttemptAcquire(request);
        using var globalRefused = global.AttemptAcquire(request);
        using var policyAccepted = policy.AttemptAcquire(request);
        using var policyRefused = policy.AttemptAcquire(request);
        using var running = concurrency.AttemptAcquire(request);
        using var concurrencyRefused = concurrency.AttemptAcquire(request);

        RetryAfter(globalRefused)
            .Should()
            .BeCloseTo(TimeSpan.FromMinutes(1), TimeSpan.FromSeconds(10));
        RetryAfter(policyRefused)
            .Should()
            .BeCloseTo(TimeSpan.FromMinutes(1), TimeSpan.FromSeconds(10));
        concurrencyRefused.IsAcquired.Should().BeFalse();
        RetryAfter(concurrencyRefused).Should().BeNull();
    }

    private static TimeSpan? RetryAfter(RateLimitLease lease)
    {
        return lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter)
            ? retryAfter
            : null;
    }

    [Fact]
    public void LastingWritesShareADailyBudgetPerAccountWithoutAStaffRole()
    {
        using var sut = ClientRequestRateLimiter.CreateLastingWrites(2);
        var member = Guid.NewGuid();
        var editor = Guid.NewGuid();

        var accepted = Enumerable
            .Range(0, 5)
            .Count(_ => sut.AttemptAcquire(LastingWrite(member)).IsAcquired);
        var acceptedForStaff = Enumerable
            .Range(0, 5)
            .Count(_ => sut.AttemptAcquire(LastingWrite(editor, StaffRole.Editor)).IsAcquired);

        accepted.Should().Be(2);
        acceptedForStaff.Should().Be(5);
        sut.AttemptAcquire(LastingWrite(Guid.NewGuid())).IsAcquired.Should().BeTrue();
        sut.AttemptAcquire(NewContext(IPAddress.Loopback, member)).IsAcquired.Should().BeTrue();
    }

    private static DefaultHttpContext LastingWrite(
        Guid userId,
        StaffRole staffRole = StaffRole.None
    )
    {
        var context = NewContext(IPAddress.Loopback, userId);
        context.SetEndpoint(
            new Endpoint(
                _ => Task.CompletedTask,
                new EndpointMetadataCollection(new LastingWriteAttribute()),
                "test"
            )
        );
        ((ClaimsIdentity)context.User.Identity!).AddClaims(
            ClaimsPrincipalExtensions
                .RolesOf(staffRole)
                .Select(role => new Claim(ClaimTypes.Role, role))
        );
        return context;
    }

    private static DefaultHttpContext NewContext(
        IPAddress address,
        Guid? userId = null,
        string? policyName = null
    )
    {
        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = address;
        if (policyName is not null)
        {
            context.SetEndpoint(
                new Endpoint(
                    _ => Task.CompletedTask,
                    new EndpointMetadataCollection(new EnableRateLimitingAttribute(policyName)),
                    "test"
                )
            );
        }

        if (userId is not null)
        {
            context.User = new ClaimsPrincipal(
                new ClaimsIdentity(
                    [new Claim(ClaimTypes.NameIdentifier, userId.Value.ToString())],
                    "test"
                )
            );
        }

        return context;
    }
}
