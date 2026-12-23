namespace CodigoActivo.Infrastructure.Security;

/// <summary>
/// The optional <c>DATA_PROTECTION_KEY_PREVIOUS</c> deployment secret: the key the database may still
/// be encrypted under, which <see cref="DataProtectionKeyRotation"/> alone uses.
/// </summary>
/// <param name="RootKey">The key, or <see langword="null"/> when none is configured.</param>
public sealed record PreviousDataProtectionKey(DataProtectionRootKey? RootKey);
