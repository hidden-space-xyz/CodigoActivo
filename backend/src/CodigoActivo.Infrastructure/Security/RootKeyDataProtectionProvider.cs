using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.DataProtection;
using NSec.Cryptography;

namespace CodigoActivo.Infrastructure.Security;

/// <summary>
/// Protects payloads with XChaCha20-Poly1305 through NSec (libsodium) under the key that
/// <see cref="DataProtectionRootKey"/> derives for <see cref="KeyPurpose"/>, so nothing but
/// <c>DATA_PROTECTION_KEY</c> is needed to read them back. A payload is a fresh random 24-byte nonce
/// followed by the ciphertext and its 16-byte tag. The purposes of the protector, each prefixed with
/// its length, are authenticated as associated data, so a payload only opens with a protector created
/// for the same purposes in the same order.
/// </summary>
public sealed class RootKeyDataProtectionProvider : IDataProtectionProvider, IDisposable
{
    /// <summary>
    /// Label that separates this key from any other key derived from the root key.
    /// </summary>
    public const string KeyPurpose = "CodigoActivo.DataProtection.v1";

    private static readonly AeadAlgorithm Algorithm = AeadAlgorithm.XChaCha20Poly1305;

    private readonly Key key;

    /// <summary>
    /// Initializes the provider with the key derived from <paramref name="rootKey"/>.
    /// </summary>
    /// <param name="rootKey">Root key of the deployment.</param>
    public RootKeyDataProtectionProvider(DataProtectionRootKey rootKey)
    {
        ArgumentNullException.ThrowIfNull(rootKey);
        key = rootKey.DeriveKey(KeyPurpose, Algorithm);
    }

    /// <summary>
    /// Creates a protector for <paramref name="purpose"/>.
    /// </summary>
    /// <param name="purpose">Purpose that payloads of the protector are bound to.</param>
    /// <returns>The protector.</returns>
    public IDataProtector CreateProtector(string purpose)
    {
        return new Protector(key, []).CreateProtector(purpose);
    }

    /// <summary>
    /// Releases the derived key.
    /// </summary>
    public void Dispose()
    {
        key.Dispose();
    }

    private sealed class Protector(Key key, byte[] purposes) : IDataProtector
    {
        public IDataProtector CreateProtector(string purpose)
        {
            ArgumentNullException.ThrowIfNull(purpose);

            var encoded = Encoding.UTF8.GetBytes(purpose);
            var chain = new byte[purposes.Length + sizeof(int) + encoded.Length];
            purposes.CopyTo(chain, 0);
            BinaryPrimitives.WriteInt32BigEndian(chain.AsSpan(purposes.Length), encoded.Length);
            encoded.CopyTo(chain, purposes.Length + sizeof(int));
            return new Protector(key, chain);
        }

        public byte[] Protect(byte[] plaintext)
        {
            ArgumentNullException.ThrowIfNull(plaintext);

            var payload = new byte[Algorithm.NonceSize + plaintext.Length + Algorithm.TagSize];
            var nonce = payload.AsSpan(0, Algorithm.NonceSize);
            RandomNumberGenerator.Fill(nonce);
            Algorithm.Encrypt(key, nonce, purposes, plaintext, payload.AsSpan(nonce.Length));
            return payload;
        }

        public byte[] Unprotect(byte[] protectedData)
        {
            ArgumentNullException.ThrowIfNull(protectedData);

            var plaintextLength = protectedData.Length - Algorithm.NonceSize - Algorithm.TagSize;
            if (plaintextLength >= 0)
            {
                var plaintext = new byte[plaintextLength];
                if (
                    Algorithm.Decrypt(
                        key,
                        protectedData.AsSpan(0, Algorithm.NonceSize),
                        purposes,
                        protectedData.AsSpan(Algorithm.NonceSize),
                        plaintext
                    )
                )
                {
                    return plaintext;
                }
            }

            throw new CryptographicException(
                "The payload was altered, is not a payload or was protected for other purposes."
            );
        }
    }
}
