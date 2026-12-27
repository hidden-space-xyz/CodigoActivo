using CodigoActivo.Application.Accounts.Passwords;
using CodigoActivo.Domain.Users;

namespace CodigoActivo.Application.Accounts.SecondFactor;

/// <summary>
/// Makes the signed-in user prove both factors again before giving someone else permissions, which
/// would outlive a stolen session.
/// </summary>
/// <param name="users">Repository used to persist and retrieve users.</param>
/// <param name="currentUser">Person the use case runs for.</param>
/// <param name="accountLock">Runs the check of the code with the account locked.</param>
/// <param name="passwordAttempts">Guard that verifies, counts and locks account passwords.</param>
/// <param name="secondFactor">Guard that verifies, counts and locks second-factor codes.</param>
/// <param name="clock">Clock used to obtain consistent application timestamps.</param>
public sealed class PermissionGrantGuard(
    IUserRepository users,
    ICurrentUser currentUser,
    AccountLock accountLock,
    PasswordAttemptGuard passwordAttempts,
    SecondFactorGuard secondFactor,
    IClock clock
)
{
    /// <summary>
    /// Verifies the password of the signed-in user and then a code of their second factor.
    /// </summary>
    /// <param name="password">Password typed again.</param>
    /// <param name="code">
    /// Code emailed for <see cref="ConfirmationCodePurpose.PermissionGrant"/> or shown by the
    /// authenticator application.
    /// </param>
    /// <param name="ct">Cancellation token used to stop the asynchronous operation.</param>
    /// <returns>
    /// A task whose result is success,
    /// <see cref="ApplicationErrorCode.UserCurrentPasswordIncorrect"/> for a wrong, missing or
    /// locked password, or the failure of <see cref="SecondFactorGuard.VerifyLockedAsync"/>.
    /// </returns>
    public async Task<Result> VerifyAsync(string? password, string? code, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(password))
        {
            return PasswordIncorrect();
        }

        var user = await users.GetByIdAsync(currentUser.RequiredId(), ct);
        if (user is null || !await passwordAttempts.VerifyReauthenticationAsync(user, password, ct))
        {
            return PasswordIncorrect();
        }

        var verifiedHash = user.PasswordHash;
        return await accountLock.RunAsync(
            user,
            async attempt =>
                PasswordAttemptGuard.StillVerified(user, verifiedHash, clock.UtcNow)
                    ? await secondFactor.VerifyLockedAsync(
                        user,
                        code ?? string.Empty,
                        SecondFactorPurpose.PermissionGrant,
                        clock.UtcNow,
                        attempt
                    )
                    : PasswordIncorrect(),
            PasswordIncorrect(),
            ct
        );
    }

    private static Result PasswordIncorrect()
    {
        return Error.Validation(ApplicationErrorCode.UserCurrentPasswordIncorrect);
    }
}
