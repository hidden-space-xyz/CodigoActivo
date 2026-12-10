using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using CodigoActivo.Application.Abstractions.Security;
using NSec.Cryptography;

namespace CodigoActivo.Infrastructure.Security;

/// <summary>
/// Hashes and verifies passwords with Argon2id through NSec (libsodium), at the fixed cost of
/// libsodium's interactive limits (<c>crypto_pwhash_argon2id_OPSLIMIT_INTERACTIVE</c> and
/// <c>crypto_pwhash_argon2id_MEMLIMIT_INTERACTIVE</c>), which NSec does not expose, and the single
/// lane libsodium supports. A stored hash with other cost parameters never verifies.
/// </summary>
public sealed class Argon2idPasswordHasher : IPasswordHasher
{
    private const string Prefix = "argon2id";
    private const int MaxEncodedHashLength = 128;

    private const int SaltSize = 16;
    private const int HashSize = 32;
    private const int OpsLimitInteractive = 2;
    private const int MemLimitInteractiveKiB = 64 * 1024;
    private const int Parallelism = 1;

    private static readonly Argon2id Algorithm = PasswordBasedKeyDerivationAlgorithm.Argon2id(
        new Argon2Parameters
        {
            DegreeOfParallelism = Parallelism,
            MemorySize = MemLimitInteractiveKiB,
            NumberOfPasses = OpsLimitInteractive,
        }
    );

    private static readonly int EncodedSaltLength = Convert
        .ToBase64String(new byte[SaltSize])
        .Length;
    private static readonly int EncodedHashLength = Convert
        .ToBase64String(new byte[HashSize])
        .Length;

    /// <summary>
    /// Hashes a password with a fresh random salt.
    /// </summary>
    /// <param name="password">Plain-text password to hash.</param>
    /// <returns>
    /// The algorithm, its cost parameters, the salt and the hash, separated by <c>$</c>.
    /// </returns>
    public string Hash(string password)
    {
        var salt = RandomNumberGenerator.GetBytes(SaltSize);
        var hash = Compute(password, salt);

        return string.Join(
            '$',
            Prefix,
            OpsLimitInteractive,
            MemLimitInteractiveKiB,
            Parallelism,
            Convert.ToBase64String(salt),
            Convert.ToBase64String(hash)
        );
    }

    /// <summary>
    /// Verifies a password against a hash produced by <see cref="Hash"/>, comparing in constant
    /// time.
    /// </summary>
    /// <param name="password">Plain-text password to verify.</param>
    /// <param name="hash">Encoded password hash to verify against.</param>
    /// <returns>
    /// <see langword="true"/> when the password matches; <see langword="false"/> when it does not
    /// or the hash is malformed or uses other cost parameters.
    /// </returns>
    public bool Verify(string password, string hash)
    {
        if (hash.Length > MaxEncodedHashLength)
        {
            return false;
        }

        var parts = hash.Split('$');
        if (parts.Length is not 6 || !string.Equals(parts[0], Prefix, StringComparison.Ordinal))
        {
            return false;
        }

        if (
            !int.TryParse(parts[1], CultureInfo.InvariantCulture, out var passes)
            || !int.TryParse(parts[2], CultureInfo.InvariantCulture, out var memoryKiB)
            || !int.TryParse(parts[3], CultureInfo.InvariantCulture, out var parallelism)
            || passes != OpsLimitInteractive
            || memoryKiB != MemLimitInteractiveKiB
            || parallelism != Parallelism
            || parts[4].Length != EncodedSaltLength
            || parts[5].Length != EncodedHashLength
        )
        {
            return false;
        }

        byte[] salt,
            expected;
        try
        {
            salt = Convert.FromBase64String(parts[4]);
            expected = Convert.FromBase64String(parts[5]);
        }
        catch (FormatException)
        {
            return false;
        }

        if (salt.Length != SaltSize || expected.Length != HashSize)
        {
            return false;
        }

        var actual = Compute(password, salt);
        try
        {
            return CryptographicOperations.FixedTimeEquals(actual, expected);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(actual);
        }
    }

    private static byte[] Compute(string password, byte[] salt)
    {
        var passwordBytes = Encoding.UTF8.GetBytes(password);
        try
        {
            return Algorithm.DeriveBytes(passwordBytes, salt, HashSize);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(passwordBytes);
        }
    }
}
