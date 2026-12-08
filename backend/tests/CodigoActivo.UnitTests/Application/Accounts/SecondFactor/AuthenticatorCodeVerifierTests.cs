using AwesomeAssertions;
using CodigoActivo.Application.Abstractions.Security;
using CodigoActivo.Application.Accounts.SecondFactor;
using CodigoActivo.UnitTests.TestSupport;
using NSubstitute;
using Xunit;

namespace CodigoActivo.UnitTests.Application.Accounts.SecondFactor;

public sealed class AuthenticatorCodeVerifierTests
{
    private static readonly string Secret = AuthenticatorSecrets.Rfc6238;
    private static readonly string ProtectedSecret = FakeSecretProtector.Prefix + Secret;

    private readonly ITotpService totp = Substitute.For<ITotpService>();
    private readonly TestClock clock = new();
    private readonly AuthenticatorCodeVerifier sut;

    public AuthenticatorCodeVerifierTests()
    {
        sut = new AuthenticatorCodeVerifier(totp, new FakeSecretProtector(), clock);
    }

    [Fact]
    public void MatchNoKeyReturnsNullWithoutConsultingTotp()
    {
        sut.Match(null, "123456").Should().BeNull();

        totp.DidNotReceiveWithAnyArgs().MatchStep(default!, default!, default);
    }

    [Fact]
    public void MatchUnreadableKeyReturnsNull()
    {
        sut.Match("not-protected", "123456").Should().BeNull();

        totp.DidNotReceiveWithAnyArgs().MatchStep(default!, default!, default);
    }

    [Fact]
    public void MatchDecryptsTheKeyAndReturnsTheMatchedStep()
    {
        totp.MatchStep(Secret, "123456", clock.UtcNow).Returns(7);

        sut.Match(ProtectedSecret, "123456").Should().Be(7);
    }

    [Fact]
    public void MatchCodeRejectedByTotpReturnsNull()
    {
        totp.MatchStep(Secret, "000000", clock.UtcNow).Returns(default(long?));

        sut.Match(ProtectedSecret, "000000").Should().BeNull();
    }
}
