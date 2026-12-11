using System.Security.Cryptography;
using System.Text;
using AwesomeAssertions;
using CodigoActivo.Infrastructure.Security;
using CodigoActivo.UnitTests.TestSupport;
using Xunit;

namespace CodigoActivo.UnitTests.Infrastructure.Security;

public sealed class HmacOneTimeCodeHasherTests : IDisposable
{
    private const string SequentialRootKey = "AAECAwQFBgcICQoLDA0ODxAREhMUFRYXGBkaGxwdHh8=";

    private readonly HmacOneTimeCodeHasher sut = new(
        DataProtectionRootKeys.FromBase64(SequentialRootKey)
    );

    public void Dispose()
    {
        sut.Dispose();
    }

    [Fact]
    public void VerifySameCodeAsHashReturnsTrue()
    {
        var hash = sut.Hash("123456");

        sut.Verify("123456", hash).Should().BeTrue();
    }

    [Fact]
    public void VerifyWrongCodeReturnsFalse()
    {
        var hash = sut.Hash("123456");

        sut.Verify("123457", hash).Should().BeFalse();
    }

    [Fact]
    public void HashAnyCodeProducesTheBase64HmacSha256UnderTheKeyDerivedForOneTimeCodes()
    {
        var key = HKDF.DeriveKey(
            HashAlgorithmName.SHA256,
            Convert.FromBase64String(SequentialRootKey),
            32,
            info: Encoding.UTF8.GetBytes(HmacOneTimeCodeHasher.KeyPurpose)
        );
        var expected = HMACSHA256.HashData(key, Encoding.UTF8.GetBytes("a-link-token"));

        sut.Hash("a-link-token").Should().Be(Convert.ToBase64String(expected));
    }

    [Fact]
    public void VerifyHashUnderAnotherRootKeyReturnsFalse()
    {
        using var other = new HmacOneTimeCodeHasher(DataProtectionRootKeys.Random());

        sut.Verify("123456", other.Hash("123456")).Should().BeFalse();
    }

    [Theory]
    [InlineData("")]
    [InlineData("!!!")]
    [InlineData("fake:123456")]
    [InlineData("AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA==")]
    [InlineData("AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA==")]
    public void VerifyMalformedHashReturnsFalse(string malformed)
    {
        sut.Verify("123456", malformed).Should().BeFalse();
    }
}
