namespace CodigoActivo.Application.Accounts.SecondFactor;

/// <summary>
/// What the signed-in user asks for an emailed confirmation code for, which its email names. The
/// code replaces any other one of the account and authorizes nothing else.
/// </summary>
public enum ConfirmationCodePurpose
{
    /// <summary>
    /// Deleting the own account, which the initial administrator may never ask for.
    /// </summary>
    AccountDeletion,

    /// <summary>
    /// Moving the account to another email.
    /// </summary>
    EmailChange,

    /// <summary>
    /// Starting to enroll an authenticator application instead of emailed codes.
    /// </summary>
    AuthenticatorSetup,

    /// <summary>
    /// Giving a staff role or designating the account for data protection, which only the initial
    /// administrator does.
    /// </summary>
    PermissionGrant,
}
