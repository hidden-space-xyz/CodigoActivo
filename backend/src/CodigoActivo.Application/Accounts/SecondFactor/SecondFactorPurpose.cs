namespace CodigoActivo.Application.Accounts.SecondFactor;

/// <summary>
/// What a second-factor code authorizes. An emailed code only serves the purpose its email named;
/// a code of the authenticator application, which names none, serves any.
/// </summary>
public enum SecondFactorPurpose
{
    /// <summary>
    /// Logging in.
    /// </summary>
    Login,

    /// <summary>
    /// Opening a consultation of the blocked data.
    /// </summary>
    BlockedDataConsultation,

    /// <summary>
    /// Deleting the own account.
    /// </summary>
    AccountDeletion,

    /// <summary>
    /// Moving the account to another email.
    /// </summary>
    EmailChange,

    /// <summary>
    /// Starting to enroll an authenticator application.
    /// </summary>
    AuthenticatorSetup,

    /// <summary>
    /// Returning from the authenticator application to emailed codes.
    /// </summary>
    AuthenticatorRemoval,

    /// <summary>
    /// Giving a staff role or designating the account for data protection.
    /// </summary>
    PermissionGrant,
}

/// <summary>
/// Ties emailed codes to what they authorize.
/// </summary>
internal static class SecondFactorCodes
{
    /// <summary>
    /// Gets the text of an emailed code that is hashed and verified: the code with its purpose, so
    /// a code sent for one purpose is a wrong code for every other.
    /// </summary>
    /// <param name="purpose">What the code authorizes.</param>
    /// <param name="code">Code as emailed or typed.</param>
    /// <returns>The text to hash or verify.</returns>
    public static string For(SecondFactorPurpose purpose, string code)
    {
        return $"{purpose}:{code.Trim()}".ToLowerInvariant();
    }

    /// <summary>
    /// Gets what the account stores of an emailed code: its hash after its purpose, so a later login
    /// can tell whether the code in the mailbox serves it.
    /// </summary>
    /// <param name="purpose">What the code authorizes.</param>
    /// <param name="hash">Hash of the text <see cref="For"/> returns.</param>
    /// <returns>The value to store.</returns>
    public static string Stored(SecondFactorPurpose purpose, string hash)
    {
        return $"{purpose}:{hash}";
    }

    /// <summary>
    /// Gets the hash of a stored code when it was emailed for a purpose.
    /// </summary>
    /// <param name="purpose">What the code must authorize.</param>
    /// <param name="stored">Value <see cref="Stored"/> built, if there is one.</param>
    /// <returns>
    /// The hash, or <see langword="null"/> without a code or with one emailed for something else.
    /// </returns>
    public static string? HashFor(SecondFactorPurpose purpose, string? stored)
    {
        var prefix = Stored(purpose, string.Empty);
        return stored?.StartsWith(prefix, StringComparison.Ordinal) is true
            ? stored[prefix.Length..]
            : null;
    }

    /// <summary>
    /// Gets what a confirmation code authorizes.
    /// </summary>
    /// <param name="purpose">Purpose the signed-in user asked the code for.</param>
    /// <returns>What the code authorizes.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The purpose is not a known one.</exception>
    public static SecondFactorPurpose Authorizes(ConfirmationCodePurpose purpose)
    {
        return purpose switch
        {
            ConfirmationCodePurpose.AccountDeletion => SecondFactorPurpose.AccountDeletion,
            ConfirmationCodePurpose.EmailChange => SecondFactorPurpose.EmailChange,
            ConfirmationCodePurpose.AuthenticatorSetup => SecondFactorPurpose.AuthenticatorSetup,
            ConfirmationCodePurpose.PermissionGrant => SecondFactorPurpose.PermissionGrant,
            _ => throw new ArgumentOutOfRangeException(nameof(purpose), purpose, null),
        };
    }
}
