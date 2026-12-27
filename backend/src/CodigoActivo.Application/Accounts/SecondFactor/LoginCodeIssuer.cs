using System.Globalization;
using System.Security.Cryptography;
using CodigoActivo.Application.Abstractions.Email;
using CodigoActivo.Application.Accounts.Notifications;
using CodigoActivo.Application.Common.Diagnostics;
using CodigoActivo.Domain.Users;
using Microsoft.Extensions.Logging;

namespace CodigoActivo.Application.Accounts.SecondFactor;

/// <summary>
/// Generates, emails and stores the six-digit one-time codes of email-based second-factor
/// challenges. Every issue first applies <see cref="User.MayReceiveLoginCode"/> and stages the hash
/// only once the email was queued; a code the email guard refuses answers
/// <see cref="ApplicationErrorCode.TwoFactorResendCooldownActive"/> and any other sending failure
/// <see cref="ApplicationErrorCode.EmailSendFailed"/>. The resend cooldown is not checked when
/// issuing: callers check it first, through <see cref="RefusalOf"/> or the age of the stored code.
/// </summary>
/// <param name="codeHasher">Hasher used so the code is never stored in plaintext.</param>
/// <param name="options">Second-factor configuration.</param>
/// <param name="accountEmails">Builder and sender of account emails.</param>
/// <param name="logger">Logger used to record delivery failures.</param>
public sealed class LoginCodeIssuer(
    IOneTimeCodeHasher codeHasher,
    TwoFactorOptions options,
    AccountEmails accountEmails,
    ILogger<LoginCodeIssuer> logger
)
{
    private const int CodeDigits = 6;
    private static readonly int CodeSpace = (int)Math.Pow(10, CodeDigits);

    /// <summary>
    /// Emails a fresh code to the user and stages its hash on the entity. The caller commits.
    /// </summary>
    /// <param name="user">User whose challenge receives the code.</param>
    /// <param name="now">Current timestamp.</param>
    /// <param name="ct">Cancellation token used to stop the asynchronous operation.</param>
    /// <returns>A task whose result indicates success or contains the application error.</returns>
    public Task<Result> IssueAsync(User user, DateTimeOffset now, CancellationToken ct)
    {
        return IssueCoreAsync(
            user,
            SecondFactorPurpose.Login,
            now,
            accountEmails.SendLoginCodeEmailAsync,
            ct
        );
    }

    /// <summary>
    /// Emails a fresh code that confirms a change of the account, named by
    /// <paramref name="purpose"/>, and stages its hash on the entity. The code lives in the same
    /// fields as the login code, so it shares its lifetime, its resend cooldown and the
    /// second-factor lockout. The caller commits.
    /// </summary>
    /// <param name="user">User whose change receives the code.</param>
    /// <param name="purpose">Change the code confirms, which the email names.</param>
    /// <param name="now">Current timestamp.</param>
    /// <param name="ct">Cancellation token used to stop the asynchronous operation.</param>
    /// <returns>A task whose result indicates success or contains the application error.</returns>
    public Task<Result> IssueConfirmationAsync(
        User user,
        ConfirmationCodePurpose purpose,
        DateTimeOffset now,
        CancellationToken ct
    )
    {
        return IssueCoreAsync(
            user,
            SecondFactorCodes.Authorizes(purpose),
            now,
            (recipient, code, cancellation) =>
                accountEmails.SendConfirmationCodeEmailAsync(
                    recipient,
                    purpose,
                    code,
                    cancellation
                ),
            ct
        );
    }

    /// <summary>
    /// Emails a fresh code that confirms opening a consultation of the blocked data and stages its
    /// hash on the entity. The code lives in the same fields as the login code, so it shares its
    /// lifetime, its resend cooldown and the second-factor lockout. The caller commits.
    /// </summary>
    /// <param name="user">Account designated for data protection.</param>
    /// <param name="now">Current timestamp.</param>
    /// <param name="ct">Cancellation token used to stop the asynchronous operation.</param>
    /// <returns>A task whose result indicates success or contains the application error.</returns>
    public Task<Result> IssueBlockedDataConsultationAsync(
        User user,
        DateTimeOffset now,
        CancellationToken ct
    )
    {
        return IssueCoreAsync(
            user,
            SecondFactorPurpose.BlockedDataConsultation,
            now,
            accountEmails.SendBlockedDataConsultationCodeEmailAsync,
            ct
        );
    }

    /// <summary>
    /// Tells why a new code may not be emailed to the user now: the account may not receive codes
    /// (<see cref="User.MayReceiveLoginCode"/>) or the last one was sent within the resend
    /// cooldown.
    /// </summary>
    /// <param name="user">User who asks for a new code.</param>
    /// <param name="now">Current timestamp.</param>
    /// <returns>The failed result, or <see langword="null"/> when a new code may be sent.</returns>
    public Result? RefusalOf(User user, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(user);

        var allowed = user.MayReceiveLoginCode(now);
        if (allowed.IsFailure)
        {
            return allowed;
        }

        if (user.LoginCode.IsResendCoolingDown(now, options.ResendCooldown))
        {
            return Error.Conflict(ApplicationErrorCode.TwoFactorResendCooldownActive);
        }

        return null;
    }

    private async Task<Result> IssueCoreAsync(
        User user,
        SecondFactorPurpose purpose,
        DateTimeOffset now,
        Func<User, string, CancellationToken, Task> send,
        CancellationToken ct
    )
    {
        var allowed = user.MayReceiveLoginCode(now);
        if (allowed.IsFailure)
        {
            return allowed;
        }

        var code = GenerateCode();
        try
        {
            await send(user, code, ct);
        }
        catch (EmailRateLimitedException)
        {
            return Error.Conflict(ApplicationErrorCode.TwoFactorResendCooldownActive);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.EmailSendFailed(EmailKind.TwoFactorCode, ex);
            return Error.Conflict(ApplicationErrorCode.EmailSendFailed);
        }

        return user.IssueLoginCode(
            SecondFactorCodes.Stored(
                purpose,
                codeHasher.Hash(SecondFactorCodes.For(purpose, code))
            ),
            now,
            options.ChallengeLifetime
        );
    }

    private static string GenerateCode()
    {
        return RandomNumberGenerator
            .GetInt32(CodeSpace)
            .ToString($"D{CodeDigits}", CultureInfo.InvariantCulture);
    }
}
