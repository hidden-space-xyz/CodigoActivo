using CodigoActivo.Application.Abstractions.Security;
using CodigoActivo.Application.Accounts.SecondFactor;

namespace CodigoActivo.UnitTests.TestSupport;

public sealed class FakeOneTimeCodeHasher : IOneTimeCodeHasher
{
    public const string Prefix = "code:";

    public static string HashOf(SecondFactorPurpose purpose, string code)
    {
        return $"{purpose}:{Prefix}" + $"{purpose}:{code}".ToLowerInvariant();
    }

    public static string HashOf(ConfirmationCodePurpose purpose, string code)
    {
        return HashOf(Enum.Parse<SecondFactorPurpose>(purpose.ToString()), code);
    }

    public string Hash(string code)
    {
        return Prefix + code;
    }

    public bool Verify(string code, string hash)
    {
        return string.Equals(hash, Prefix + code, StringComparison.Ordinal);
    }
}
