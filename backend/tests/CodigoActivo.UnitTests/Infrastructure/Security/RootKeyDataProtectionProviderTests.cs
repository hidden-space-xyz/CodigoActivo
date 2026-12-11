using System.Security.Cryptography;
using AwesomeAssertions;
using CodigoActivo.Infrastructure.Security;
using CodigoActivo.UnitTests.TestSupport;
using Microsoft.AspNetCore.DataProtection;
using Xunit;

namespace CodigoActivo.UnitTests.Infrastructure.Security;

public sealed class RootKeyDataProtectionProviderTests : IDisposable
{
    private const int NonceSize = 24;
    private const int TagSize = 16;
    private const int PlaintextSize = 16;

    private static readonly byte[] Plaintext = RandomNumberGenerator.GetBytes(PlaintextSize);

    private readonly DataProtectionRootKey rootKey = DataProtectionRootKeys.Random();
    private readonly RootKeyDataProtectionProvider sut;

    public RootKeyDataProtectionProviderTests()
    {
        sut = new RootKeyDataProtectionProvider(rootKey);
    }

    public void Dispose()
    {
        sut.Dispose();
    }

    [Fact]
    public void ProtectHidesThePayloadBehindANonceAndATagAndUnprotectRestoresIt()
    {
        var protector = sut.CreateProtector("purpose");

        var payload = protector.Protect(Plaintext);

        payload.Should().HaveCount(NonceSize + PlaintextSize + TagSize);
        payload.Should().NotContainInConsecutiveOrder(Plaintext);
        protector.Unprotect(payload).Should().Equal(Plaintext);
    }

    [Fact]
    public void ProtectEmptyPayloadIsRestoredEmpty()
    {
        var protector = sut.CreateProtector("purpose");

        protector.Unprotect(protector.Protect([])).Should().BeEmpty();
    }

    [Fact]
    public void ProtectSamePayloadTwiceReturnsDifferentPayloads()
    {
        var protector = sut.CreateProtector("purpose");

        protector.Protect(Plaintext).Should().NotEqual(protector.Protect(Plaintext));
    }

    [Fact]
    public void UnprotectAnotherProviderOfTheSameRootKeyRestoresThePayload()
    {
        var payload = sut.CreateProtector("purpose", "sub-purpose").Protect(Plaintext);
        using var restarted = new RootKeyDataProtectionProvider(rootKey);

        restarted
            .CreateProtector("purpose", "sub-purpose")
            .Unprotect(payload)
            .Should()
            .Equal(Plaintext);
    }

    [Theory]
    [InlineData(new[] { "purpose" }, new[] { "other" })]
    [InlineData(new[] { "purpose" }, new[] { "purpose", "sub-purpose" })]
    [InlineData(new[] { "purpose", "sub-purpose" }, new[] { "purpose" })]
    [InlineData(new[] { "purpose", "sub-purpose" }, new[] { "sub-purpose", "purpose" })]
    [InlineData(new[] { "a.b", "c" }, new[] { "a", "b.c" })]
    [InlineData(new[] { "ab" }, new[] { "a", "b" })]
    public void UnprotectPayloadOfOtherPurposesThrowsCryptographicException(
        string[] protectedFor,
        string[] readFor
    )
    {
        var payload = sut.CreateProtector(protectedFor).Protect(Plaintext);

        var act = () => sut.CreateProtector(readFor).Unprotect(payload);

        act.Should().Throw<CryptographicException>();
    }

    [Fact]
    public void UnprotectPayloadUnderAnotherRootKeyThrowsCryptographicException()
    {
        var payload = sut.CreateProtector("purpose").Protect(Plaintext);
        using var rekeyed = new RootKeyDataProtectionProvider(DataProtectionRootKeys.Random());

        var act = () => rekeyed.CreateProtector("purpose").Unprotect(payload);

        act.Should().Throw<CryptographicException>();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(NonceSize)]
    [InlineData(NonceSize + PlaintextSize + TagSize - 1)]
    public void UnprotectAlteredPayloadThrowsCryptographicException(int alteredByte)
    {
        var protector = sut.CreateProtector("purpose");
        var payload = protector.Protect(Plaintext);
        payload[alteredByte] ^= 1;

        var act = () => protector.Unprotect(payload);

        act.Should().Throw<CryptographicException>();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(NonceSize + TagSize - 1)]
    public void UnprotectPayloadShorterThanNonceAndTagThrowsCryptographicException(int length)
    {
        var act = () => sut.CreateProtector("purpose").Unprotect(new byte[length]);

        act.Should().Throw<CryptographicException>();
    }
}
