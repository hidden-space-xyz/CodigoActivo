using System.Text;
using CodigoActivo.Application.Abstractions.Security;
using NSec.Cryptography;

namespace CodigoActivo.Infrastructure.Security;

/// <summary>
/// Hashes one-time codes with HMAC-SHA256 through NSec (libsodium) under a server-side key that is
/// never stored in the database, and encodes the result in Base64. The key is derived from
/// <see cref="DataProtectionRootKey"/> with <see cref="KeyPurpose"/>; changing the root key only
/// invalidates the codes still pending.
/// </summary>
public sealed class HmacOneTimeCodeHasher : IOneTimeCodeHasher, IDisposable
{
    /// <summary>
    /// Label that separates this key from any other key derived from the root key.
    /// </summary>
    public const string KeyPurpose = "CodigoActivo.OneTimeCodes.v1";

    private static readonly MacAlgorithm Algorithm = MacAlgorithm.HmacSha256;

    private readonly Key key;

    /// <summary>
    /// Initializes the hasher with the key derived from <paramref name="rootKey"/>.
    /// </summary>
    /// <param name="rootKey">Root key of the deployment.</param>
    public HmacOneTimeCodeHasher(DataProtectionRootKey rootKey)
    {
        ArgumentNullException.ThrowIfNull(rootKey);
        key = rootKey.DeriveKey(KeyPurpose, Algorithm);
    }

    /// <summary>
    /// Hashes a code for storage.
    /// </summary>
    /// <param name="code">Code to hash.</param>
    /// <returns>The Base64 HMAC-SHA256 of the code.</returns>
    public string Hash(string code)
    {
        return Convert.ToBase64String(Algorithm.Mac(key, Encoding.UTF8.GetBytes(code)));
    }

    /// <summary>
    /// Verifies a code against a hash produced by <see cref="Hash"/> in constant time.
    /// </summary>
    /// <param name="code">Code to verify.</param>
    /// <param name="hash">Encoded hash of the stored code.</param>
    /// <returns>
    /// <see langword="true"/> when the code matches; otherwise, <see langword="false"/>.
    /// </returns>
    public bool Verify(string code, string hash)
    {
        Span<byte> mac = stackalloc byte[Algorithm.MacSize];
        return Convert.TryFromBase64String(hash, mac, out var written)
            && written == mac.Length
            && Algorithm.Verify(key, Encoding.UTF8.GetBytes(code), mac);
    }

    /// <summary>
    /// Releases the derived key.
    /// </summary>
    public void Dispose()
    {
        key.Dispose();
    }
}
