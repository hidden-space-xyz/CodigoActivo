using System.Security.Claims;
using CodigoActivo.API.Accounts.Contracts;
using CodigoActivo.API.Attributes;
using CodigoActivo.API.Contracts;
using CodigoActivo.API.Controllers.Abstractions;
using CodigoActivo.API.Diagnostics;
using CodigoActivo.API.Errors;
using CodigoActivo.API.Security;
using CodigoActivo.Application.Abstractions.Messaging;
using CodigoActivo.Application.Accounts.Commands;
using CodigoActivo.Application.Accounts.Contracts;
using CodigoActivo.Application.Accounts.Queries;
using CodigoActivo.Application.Accounts.SecondFactor;
using CodigoActivo.Application.Users.Contracts;
using CodigoActivo.Application.Users.Queries;
using CodigoActivo.Domain.Common;
using CodigoActivo.Domain.Users;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.AspNetCore.RateLimiting;

namespace CodigoActivo.API.Accounts;

/// <summary>
/// Exposes the anonymous account flows (registration, email verification and change, password
/// reset and the two-step login), the second-factor settings of the signed-in user, logout and the
/// signed-in user.
/// </summary>
[ApiController]
[Route("api/auth")]
public class AuthController : ApiControllerBase
{
    /// <summary>
    /// Issues an antiforgery request token, storing its cookie, and names the header that must echo
    /// the token on every unsafe request.
    /// </summary>
    /// <param name="antiforgery">
    /// Antiforgery service that issues the cookie and request token pair.
    /// </param>
    /// <returns>An HTTP response containing the request token and its header name.</returns>
    [HttpGet("csrf")]
    [AllowAnonymous]
    [OutputCache(NoStore = true)]
    public ActionResult<CsrfTokenResponse> Csrf([FromServices] IAntiforgery antiforgery)
    {
        var tokens = antiforgery.GetAndStoreTokens(HttpContext);
        return Ok(
            new CsrfTokenResponse(
                tokens.RequestToken ?? string.Empty,
                tokens.HeaderName ?? "X-CSRF-TOKEN"
            )
        );
    }

    /// <summary>
    /// Registers a new user account from the validated request. Every valid request answers 204,
    /// whether or not the email already has an account; the mail sent to the address tells its
    /// owner how to go on.
    /// </summary>
    /// <param name="request">Validated client request data.</param>
    /// <param name="handler">Application handler that executes the requested use case.</param>
    /// <param name="ct">Cancellation token used to stop the asynchronous operation.</param>
    /// <returns>A 204 response, or an error response.</returns>
    [HttpPost("register")]
    [UniformDuration]
    [AllowAnonymous]
    [EnableRateLimiting(SecurityPolicies.Credentials)]
    [PasswordHashing]
    public async Task<ActionResult> RegisterAsync(
        [FromBody] RegisterRequest request,
        [FromServices] ICommandHandler<RegisterCommand, Result> handler,
        CancellationToken ct
    )
    {
        return ToNoContent(await handler.HandleAsync(request.ToCommand(), ct));
    }

    /// <summary>
    /// Verifies the email of a new account with the code of the link emailed to it. It needs no
    /// session and returns none of the account's data, since whoever opens the link may not be the
    /// person who registered.
    /// </summary>
    /// <param name="userId">Identifier of the account to verify.</param>
    /// <param name="request">Validated client request data.</param>
    /// <param name="handler">Application handler that executes the requested use case.</param>
    /// <param name="ct">Cancellation token used to stop the asynchronous operation.</param>
    /// <returns>A 204 response, or an error response.</returns>
    [HttpPatch("{userId:guid}/verify")]
    [AllowAnonymous]
    [EnableRateLimiting(SecurityPolicies.Credentials)]
    public async Task<ActionResult> VerifyAsync(
        Guid userId,
        [FromBody] VerifyRequest request,
        [FromServices] ICommandHandler<VerifyUserCommand, Result> handler,
        CancellationToken ct
    )
    {
        return ToNoContent(
            await handler.HandleAsync(new VerifyUserCommand(UserId.From(userId), request.Otp), ct)
        );
    }

    /// <summary>
    /// Emails a new verification link to the account that waits for verification with the given
    /// email. It answers 204 for every valid request, so it never tells whether the address has an
    /// account.
    /// </summary>
    /// <param name="request">Validated client request data.</param>
    /// <param name="handler">Application handler that executes the requested use case.</param>
    /// <param name="ct">Cancellation token used to stop the asynchronous operation.</param>
    /// <returns>A 204 response, or an error response.</returns>
    [HttpPost("resend-verification")]
    [UniformDuration]
    [AllowAnonymous]
    [EnableRateLimiting(SecurityPolicies.Credentials)]
    public async Task<ActionResult> ResendVerificationAsync(
        [FromBody] ResendVerificationRequest request,
        [FromServices] ICommandHandler<ResendVerificationCommand, Result> handler,
        CancellationToken ct
    )
    {
        return ToNoContent(await handler.HandleAsync(request.ToCommand(), ct));
    }

    /// <summary>
    /// Moves an account to the new email its holder asked for, with the code of the link emailed to
    /// that address. It needs no session, so the link also works on another device.
    /// </summary>
    /// <param name="userId">Identifier of the account whose email changes.</param>
    /// <param name="request">Validated client request data.</param>
    /// <param name="handler">Application handler that executes the requested use case.</param>
    /// <param name="ct">Cancellation token used to stop the asynchronous operation.</param>
    /// <returns>A 204 response, or an error response.</returns>
    [HttpPatch("{userId:guid}/confirm-email")]
    [AllowAnonymous]
    [EnableRateLimiting(SecurityPolicies.Credentials)]
    public async Task<ActionResult> ConfirmEmailChangeAsync(
        Guid userId,
        [FromBody] VerifyRequest request,
        [FromServices] ICommandHandler<ConfirmEmailChangeCommand, Result> handler,
        CancellationToken ct
    )
    {
        return ToNoContent(
            await handler.HandleAsync(
                new ConfirmEmailChangeCommand(UserId.From(userId), request.Otp),
                ct
            )
        );
    }

    /// <summary>
    /// Emails a password reset link to the account with the given email. It answers 204 for every
    /// valid request, so it never tells whether the address has an account.
    /// </summary>
    /// <param name="request">Validated client request data.</param>
    /// <param name="handler">Application handler that executes the requested use case.</param>
    /// <param name="ct">Cancellation token used to stop the asynchronous operation.</param>
    /// <returns>A 204 response, or an error response.</returns>
    [HttpPost("forgot-password")]
    [UniformDuration]
    [AllowAnonymous]
    [EnableRateLimiting(SecurityPolicies.Credentials)]
    public async Task<ActionResult> ForgotPasswordAsync(
        [FromBody] ForgotPasswordRequest request,
        [FromServices] ICommandHandler<ForgotPasswordCommand, Result> handler,
        CancellationToken ct
    )
    {
        return ToNoContent(await handler.HandleAsync(request.ToCommand(), ct));
    }

    /// <summary>
    /// Sets a new password with the code of the reset link emailed to the account. It needs no
    /// session.
    /// </summary>
    /// <param name="userId">Identifier of the account whose password is reset.</param>
    /// <param name="request">Validated client request data.</param>
    /// <param name="handler">Application handler that executes the requested use case.</param>
    /// <param name="ct">Cancellation token used to stop the asynchronous operation.</param>
    /// <returns>A 204 response, or an error response.</returns>
    [HttpPatch("{userId:guid}/reset-password")]
    [AllowAnonymous]
    [EnableRateLimiting(SecurityPolicies.Credentials)]
    [PasswordHashing]
    public async Task<ActionResult> ResetPasswordAsync(
        Guid userId,
        [FromBody] ResetPasswordRequest request,
        [FromServices] ICommandHandler<ResetPasswordCommand, Result> handler,
        CancellationToken ct
    )
    {
        return ToNoContent(await handler.HandleAsync(request.ToCommand(UserId.From(userId)), ct));
    }

    /// <summary>
    /// Executes the password step of the login. On success it stores a short-lived challenge
    /// cookie, which also remembers whether the user asked to stay signed in, and returns which
    /// second factor must be presented; no session exists yet.
    /// </summary>
    /// <param name="request">Validated client request data.</param>
    /// <param name="handler">Application handler that executes the requested use case.</param>
    /// <param name="tickets">Builds the principal of the pending second-factor challenge.</param>
    /// <param name="describe">Query handler that describes the challenge just opened.</param>
    /// <param name="ct">Cancellation token used to stop the asynchronous operation.</param>
    /// <returns>An HTTP response containing the pending challenge, or an error response.</returns>
    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting(SecurityPolicies.Credentials)]
    [PasswordHashing]
    public async Task<ActionResult<LoginChallengeResponse>> LoginAsync(
        [FromBody] LoginRequest request,
        [FromServices] ICommandHandler<LoginCommand, Result<LoginChallengeKey>> handler,
        [FromServices] TwoFactorTicketValidator tickets,
        [FromServices]
            IQueryHandler<GetLoginChallengeQuery, Result<LoginChallengeResponse>> describe,
        CancellationToken ct
    )
    {
        var result = await handler.HandleAsync(request.ToCommand(), ct);
        if (result.IsFailure)
        {
            return ToProblem(result.Error!);
        }

        var challenge = result.Value;
        var principal = await tickets.CreatePrincipalAsync(challenge, request.KeepSignedIn, ct);
        if (principal is null)
        {
            return ToProblem(ApiError.Unauthorized(ErrorCode.InvalidCredentials));
        }

        await HttpContext.SignInAsync(
            TwoFactorAuthentication.Scheme,
            principal,
            new AuthenticationProperties { IsPersistent = false, AllowRefresh = false }
        );
        return ToOk(await describe.HandleAsync(new GetLoginChallengeQuery(challenge), ct));
    }

    /// <summary>
    /// Describes the pending second-factor challenge of the caller.
    /// </summary>
    /// <param name="handler">Application handler that executes the requested use case.</param>
    /// <param name="ct">Cancellation token used to stop the asynchronous operation.</param>
    /// <returns>An HTTP response containing the pending challenge, or an error response.</returns>
    [HttpGet("login/two-factor")]
    [AllowAnonymous]
    [OutputCache(NoStore = true)]
    public async Task<ActionResult<LoginChallengeResponse>> TwoFactorChallengeAsync(
        [FromServices]
            IQueryHandler<GetLoginChallengeQuery, Result<LoginChallengeResponse>> handler,
        CancellationToken ct
    )
    {
        var challenge = await GetPendingChallengeAsync();
        if (challenge is null)
        {
            return ToProblem(ApiError.Unauthorized(ErrorCode.TwoFactorChallengeExpired));
        }

        return ToOk(await handler.HandleAsync(new GetLoginChallengeQuery(challenge), ct));
    }

    /// <summary>
    /// Completes the login with the second factor and opens the session. The session cookie is
    /// persistent, surviving the browser until its <c>user_sessions</c> row expires, only when the
    /// password step asked to keep the user signed in; otherwise the browser drops it when it
    /// closes.
    /// </summary>
    /// <param name="request">Validated client request data.</param>
    /// <param name="handler">Application handler that executes the requested use case.</param>
    /// <param name="getUser">Query handler that reads the signed-in user.</param>
    /// <param name="sessionTickets">Builds the principal of the session the login opened.</param>
    /// <param name="ct">Cancellation token used to stop the asynchronous operation.</param>
    /// <returns>An HTTP response containing the signed-in user, or an error response.</returns>
    [HttpPost("login/two-factor")]
    [AllowAnonymous]
    [EnableRateLimiting(SecurityPolicies.Credentials)]
    public async Task<ActionResult<UserResponse>> VerifyTwoFactorAsync(
        [FromBody] TwoFactorLoginRequest request,
        [FromServices] ICommandHandler<CompleteLoginCommand, Result<UserSessionId>> handler,
        [FromServices] IQueryHandler<GetAccountQuery, Result<UserResponse>> getUser,
        [FromServices] SessionTicketValidator sessionTickets,
        CancellationToken ct
    )
    {
        var pending = await GetPendingLoginAsync();
        var challenge = TwoFactorTicketValidator.ReadChallenge(pending);
        if (challenge is null)
        {
            return ToProblem(ApiError.Unauthorized(ErrorCode.TwoFactorChallengeExpired));
        }

        var result = await handler.HandleAsync(
            new CompleteLoginCommand(challenge, request.Code),
            ct
        );
        if (result.IsFailure)
        {
            return ToProblem(result.Error!);
        }

        var principal = await sessionTickets.CreatePrincipalAsync(
            challenge.UserId,
            result.Value,
            ct
        );
        if (principal is null)
        {
            return ToProblem(ApiError.Unauthorized(ErrorCode.InvalidCredentials));
        }

        await HttpContext.SignOutAsync(TwoFactorAuthentication.Scheme);
        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            principal,
            new AuthenticationProperties
            {
                IsPersistent = TwoFactorTicketValidator.ReadKeepSignedIn(pending),
                AllowRefresh = false,
            }
        );
        return ToOk(await getUser.HandleAsync(new GetAccountQuery(challenge.UserId), ct));
    }

    /// <summary>
    /// Emails a new code for the pending second-factor challenge of the caller.
    /// </summary>
    /// <param name="handler">Application handler that executes the requested use case.</param>
    /// <param name="ct">Cancellation token used to stop the asynchronous operation.</param>
    /// <returns>A 204 response, or an error response.</returns>
    [HttpPost("login/two-factor/resend")]
    [AllowAnonymous]
    [EnableRateLimiting(SecurityPolicies.Credentials)]
    public async Task<ActionResult> ResendTwoFactorCodeAsync(
        [FromServices] ICommandHandler<ResendTwoFactorCodeCommand, Result> handler,
        CancellationToken ct
    )
    {
        var challenge = await GetPendingChallengeAsync();
        if (challenge is null)
        {
            return ToProblem(ApiError.Unauthorized(ErrorCode.TwoFactorChallengeExpired));
        }

        return ToNoContent(
            await handler.HandleAsync(new ResendTwoFactorCodeCommand(challenge), ct)
        );
    }

    /// <summary>
    /// Starts enrolling an authenticator application for the signed-in user once the current
    /// password and the code emailed through <c>POST /api/me/confirmation-code</c> are accepted.
    /// </summary>
    /// <param name="request">Validated client request data.</param>
    /// <param name="handler">Application handler that executes the requested use case.</param>
    /// <param name="ct">Cancellation token used to stop the asynchronous operation.</param>
    /// <returns>An HTTP response containing the enrollment data, or an error response.</returns>
    [HttpPost("two-factor/authenticator/setup")]
    [Authorize]
    [EnableRateLimiting(SecurityPolicies.Credentials)]
    [PasswordHashing]
    public async Task<ActionResult<AuthenticatorSetupResponse>> BeginAuthenticatorSetupAsync(
        [FromBody] AuthenticatorSetupRequest request,
        [FromServices]
            ICommandHandler<BeginAuthenticatorSetupCommand, Result<AuthenticatorSetup>> handler,
        CancellationToken ct
    )
    {
        return ToOk(
            await handler.HandleAsync(request.ToCommand(), ct),
            setup => new AuthenticatorSetupResponse(setup.SharedKey, setup.AuthenticatorUri)
        );
    }

    /// <summary>
    /// Confirms the authenticator enrollment of the signed-in user with its first code.
    /// </summary>
    /// <param name="request">Validated client request data.</param>
    /// <param name="handler">Application handler that executes the requested use case.</param>
    /// <param name="ct">Cancellation token used to stop the asynchronous operation.</param>
    /// <returns>A 204 response, or an error response.</returns>
    [HttpPost("two-factor/authenticator/confirm")]
    [Authorize]
    [EnableRateLimiting(SecurityPolicies.Credentials)]
    public async Task<ActionResult> ConfirmAuthenticatorAsync(
        [FromBody] ConfirmAuthenticatorRequest request,
        [FromServices] ICommandHandler<ConfirmAuthenticatorCommand, Result> handler,
        CancellationToken ct
    )
    {
        return ToNoContent(await handler.HandleAsync(request.ToCommand(), ct));
    }

    /// <summary>
    /// Returns the signed-in user to email as their second factor, removing the authenticator.
    /// </summary>
    /// <param name="request">Validated client request data.</param>
    /// <param name="handler">Application handler that executes the requested use case.</param>
    /// <param name="ct">Cancellation token used to stop the asynchronous operation.</param>
    /// <returns>A 204 response, or an error response.</returns>
    [HttpPost("two-factor/email")]
    [Authorize]
    [EnableRateLimiting(SecurityPolicies.Credentials)]
    [PasswordHashing]
    public async Task<ActionResult> DisableAuthenticatorAsync(
        [FromBody] DisableAuthenticatorRequest request,
        [FromServices] ICommandHandler<DisableAuthenticatorCommand, Result> handler,
        CancellationToken ct
    )
    {
        return ToNoContent(await handler.HandleAsync(request.ToCommand(), ct));
    }

    /// <summary>
    /// Closes the caller's session: the server-side session row is revoked, and a pending
    /// second-factor challenge is closed on the account, before the cookies are deleted, so a
    /// surviving copy of either presented ticket stops being accepted too. The endpoint is
    /// idempotent and needs no valid session, so a ticket whose row is already gone is still
    /// answered by clearing both cookies. A session or challenge that fails to close is logged and
    /// never keeps the cookies.
    /// </summary>
    /// <param name="sessionTickets">Revokes the session of the caller.</param>
    /// <param name="challengeTickets">Closes the pending second-factor challenge.</param>
    /// <param name="logger">Logger used to record a failed session or challenge revocation.</param>
    /// <param name="ct">Cancellation token used to stop the asynchronous operation.</param>
    /// <returns>A 204 response, whatever the revocations did.</returns>
    [HttpPost("logout")]
    [AllowAnonymous]
    public async Task<IActionResult> LogoutAsync(
        [FromServices] SessionTicketValidator sessionTickets,
        [FromServices] TwoFactorTicketValidator challengeTickets,
        [FromServices] ILogger<AuthController> logger,
        CancellationToken ct
    )
    {
        try
        {
            await sessionTickets.EndSessionAsync(User, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.SessionRevocationFailed(ex);
        }

        try
        {
            var pending = await HttpContext.AuthenticateAsync(TwoFactorAuthentication.Scheme);
            await challengeTickets.EndChallengeAsync(pending.Principal, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.ChallengeRevocationFailed(ex);
        }

        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        await HttpContext.SignOutAsync(TwoFactorAuthentication.Scheme);
        return NoContent();
    }

    /// <summary>
    /// Returns the account of the signed-in user; without a valid session it answers 401.
    /// </summary>
    /// <param name="handler">Application handler that executes the requested use case.</param>
    /// <param name="ct">Cancellation token used to stop the asynchronous operation.</param>
    /// <returns>An HTTP response containing the signed-in user, or an error response.</returns>
    [HttpGet("me")]
    [Authorize]
    public async Task<ActionResult<UserResponse>> MeAsync(
        [FromServices] IQueryHandler<GetCurrentUserQuery, Result<UserResponse>> handler,
        CancellationToken ct
    )
    {
        return ToOk(await handler.HandleAsync(new GetCurrentUserQuery(), ct));
    }

    private async Task<LoginChallengeKey?> GetPendingChallengeAsync()
    {
        return TwoFactorTicketValidator.ReadChallenge(await GetPendingLoginAsync());
    }

    private async Task<ClaimsPrincipal?> GetPendingLoginAsync()
    {
        var pending = await HttpContext.AuthenticateAsync(TwoFactorAuthentication.Scheme);
        return pending.Succeeded ? pending.Principal : null;
    }
}
