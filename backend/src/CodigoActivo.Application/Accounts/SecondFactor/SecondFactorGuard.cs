using CodigoActivo.Domain.Users;

namespace CodigoActivo.Application.Accounts.SecondFactor;

/// <summary>
/// Checks the codes of an account's active second factor: on login and on the routes that ask the
/// caller for a code before a change that a session and the password alone may not make. The
/// caller holds the account row locked and reloaded, so parallel attempts are counted one after
/// another. A locked second factor refuses every code; a wrong code is counted and saved here,
/// inside the caller's transaction and together with any other staged change, because the calling
/// handler then fails, and it locks the second factor for a while once the limit is reached, so
/// short codes cannot be brute forced. The lock raises <see cref="TwoFactorLocked"/>, recorded in
/// the security log and emailed to the owner once it is committed. An accepted code is spent on
/// the account, an authenticator code by recording its time step and an emailed code by
/// clearing it, for the caller to save with its change.
/// </summary>
/// <param name="uow">Unit of work used to commit the counted failure.</param>
/// <param name="otpValidator">Validator of emailed codes.</param>
/// <param name="authenticatorCodes">Verifier of authenticator codes.</param>
/// <param name="options">Second-factor configuration.</param>
public sealed class SecondFactorGuard(
    IUnitOfWork uow,
    OtpValidator otpValidator,
    AuthenticatorCodeVerifier authenticatorCodes,
    TwoFactorOptions options
)
{
    /// <summary>
    /// Verifies a code of the account's second factor while its row is locked.
    /// </summary>
    /// <param name="user">Account, locked and reloaded by the caller.</param>
    /// <param name="code">Code from the email or the authenticator application.</param>
    /// <param name="purpose">What the code must have been emailed for.</param>
    /// <param name="now">Current timestamp.</param>
    /// <param name="ct">Cancellation token used to stop the asynchronous operation.</param>
    /// <returns>
    /// A task whose result is success, <see cref="DomainErrorCode.TwoFactorLocked"/> while the
    /// second factor is locked, or <see cref="ApplicationErrorCode.TwoFactorCodeInvalid"/> for a
    /// wrong, expired or reused code, or one emailed for another purpose.
    /// </returns>
    public async Task<Result> VerifyLockedAsync(
        User user,
        string code,
        SecondFactorPurpose purpose,
        DateTimeOffset now,
        CancellationToken ct = default
    )
    {
        ArgumentNullException.ThrowIfNull(user);

        if (user.TwoFactorLockout.IsLocked(now))
        {
            return Error.Forbidden(DomainErrorCode.TwoFactorLocked);
        }

        long? usedStep = null;
        var accepted = user.TwoFactorMethod switch
        {
            TwoFactorMethod.Authenticator => (
                usedStep = authenticatorCodes.Match(user.Authenticator.Key, code)
            )
                is { } matched
                && user.Authenticator.Accepts(matched),
            _ => otpValidator.IsCodeValid(
                SecondFactorCodes.For(purpose, code),
                SecondFactorCodes.HashFor(purpose, user.LoginCode.UsableHash(now))
            ),
        };

        if (!accepted)
        {
            user.RecordTwoFactorFailure(now, options.MaxFailedAttempts, options.LockoutDuration);
            await uow.SaveChangesAsync(ct);
            return Error.Validation(ApplicationErrorCode.TwoFactorCodeInvalid);
        }

        if (usedStep is { } step)
        {
            user.RecordAuthenticatorStep(step);
        }
        else
        {
            user.SpendLoginCode();
        }

        return Result.Success();
    }
}
