using System.Security.Cryptography;
using AwesomeAssertions;
using CodigoActivo.Infrastructure.Security;
using CodigoActivo.UnitTests.TestSupport;
using NSec.Cryptography;
using Xunit;

namespace CodigoActivo.UnitTests.Infrastructure.Security;

public sealed class DataProtectionRootKeyTests
{
    private const string SequentialRootKey = "AAECAwQFBgcICQoLDA0ODxAREhMUFRYXGBkaGxwdHh8=";

    private static readonly byte[] Message = "message"u8.ToArray();

    [Fact]
    public void DeriveKeyKnownRootKeyReturnsTheUnexportableHkdfSha256KeyOfThePurpose()
    {
        using var key = DataProtectionRootKeys
            .FromBase64(SequentialRootKey)
            .DeriveKey("CodigoActivo.Tests.v1", MacAlgorithm.HmacSha256);

        key.ExportPolicy.Should().Be(KeyExportPolicies.None);
        MacAlgorithm
            .HmacSha256.Mac(key, Message)
            .Should()
            .Equal(
                HMACSHA256.HashData(
                    Convert.FromHexString(
                        "FDC2193C0E3E7B67CBBE23D6C3C7AC3EBD0F9D621C304EFBC1A6A6F30C03FDD2"
                    ),
                    Message
                )
            );
    }

    [Fact]
    public void DeriveKeyOtherPurposeOrRootKeyReturnsAnIndependentKey()
    {
        var rootKey = DataProtectionRootKeys.FromBase64(SequentialRootKey);
        var mac = Mac(rootKey, "first-purpose");

        Mac(rootKey, "first-purpose").Should().Equal(mac);
        Mac(rootKey, "second-purpose").Should().NotEqual(mac);
        Mac(DataProtectionRootKeys.Random(), "first-purpose").Should().NotEqual(mac);
        HMACSHA256
            .HashData(Convert.FromBase64String(SequentialRootKey), Message)
            .Should()
            .NotEqual(mac);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public void DeriveKeyBlankPurposeThrows(string purpose)
    {
        var rootKey = DataProtectionRootKeys.FromBase64(SequentialRootKey);

        var act = () => rootKey.DeriveKey(purpose, MacAlgorithm.HmacSha256);

        act.Should().Throw<ArgumentException>();
    }

    [Theory]
    [InlineData(SequentialRootKey)]
    [InlineData(SequentialRootKey + "\r\n")]
    public void TryParseThirtyTwoBytesInBase64ReturnsTheRootKey(string encoded)
    {
        DataProtectionRootKey.TryParse(encoded, out var rootKey).Should().BeTrue();

        rootKey.Should().NotBeNull();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("a-separate-strong-data-protection-password")]
    [InlineData("BwcHBwcHBwcHBwcHBwcHBwcHBwcHBwcHBwcHBwcHBw==")]
    [InlineData("BwcHBwcHBwcHBwcHBwcHBwcHBwcHBwcHBwcHBwcHBwcH")]
    [InlineData("MDEyMzQ1Njc4OWFiY2RlZjAxMjM0NTY3ODlhYmNkZWYwMTIzNDU2Nzg5YWJjZGVm")]
    [InlineData("MDEyMzQ1Njc4OWFiY2RlZjAxMjM0NTY3ODlhYmNkZWY=")]
    [InlineData("AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA=")]
    public void TryParseAnythingButThirtyTwoRandomBytesInBase64ReturnsFalse(string? encoded)
    {
        DataProtectionRootKey.TryParse(encoded, out var rootKey).Should().BeFalse();

        rootKey.Should().BeNull();
    }

    private static byte[] Mac(DataProtectionRootKey rootKey, string purpose)
    {
        using var key = rootKey.DeriveKey(purpose, MacAlgorithm.HmacSha256);
        return MacAlgorithm.HmacSha256.Mac(key, Message);
    }
}
