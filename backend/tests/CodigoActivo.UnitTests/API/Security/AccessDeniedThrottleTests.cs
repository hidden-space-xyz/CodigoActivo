using AwesomeAssertions;
using CodigoActivo.API.Security;
using Xunit;

namespace CodigoActivo.UnitTests.API.Security;

public sealed class AccessDeniedThrottleTests
{
    [Fact]
    public void TryEnterOneAccountRepeatingRefusalsRecordsOnlyTheFirstOnes()
    {
        using var sut = new AccessDeniedThrottle();
        var account = Guid.NewGuid();

        var recorded = Enumerable.Range(0, 100).Count(_ => sut.TryEnter(account));

        recorded.Should().Be(10);
        sut.TryEnter(Guid.NewGuid()).Should().BeTrue("each account has its own allowance");
    }
}
