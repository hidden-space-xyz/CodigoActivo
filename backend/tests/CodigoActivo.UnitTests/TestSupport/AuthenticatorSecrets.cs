using OtpNet;

namespace CodigoActivo.UnitTests.TestSupport;

internal static class AuthenticatorSecrets
{
    public static readonly string Rfc6238 = Base32Encoding.ToString(
        "12345678901234567890"u8.ToArray()
    );
}
