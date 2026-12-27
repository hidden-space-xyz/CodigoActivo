using System.Net;
using CodigoActivo.Application.Abstractions.Email;
using CodigoActivo.Application.Abstractions.Time;
using CodigoActivo.Infrastructure.Diagnostics;

namespace CodigoActivo.Infrastructure.Communication;

/// <summary>
/// Represents the outcome of <see cref="EmailSendLimiter.TryConsume"/>.
/// </summary>
/// <param name="Scope">
/// Limit that denied the message; <see cref="EmailLimitScope.None"/> when it may be stored.
/// </param>
/// <param name="Alert">
/// Condition the caller has to log now, which may accompany an accepted message;
/// <see cref="EmailGuardAlert.None"/> when there is nothing to log.
/// </param>
public readonly record struct EmailSendDecision(EmailLimitScope Scope, EmailGuardAlert Alert);

/// <summary>
/// Enforces the email guard on the codes, the only mail limited before it is stored: an hourly and
/// a daily budget per normalized address, a daily budget per client address, and a budget shared by
/// the mail anyone can ask for, the verification, email-in-use and password-reset mail, which
/// second-factor codes never spend. Registrations and password resets are also bounded per day,
/// each on their own. Second-factor codes and password reset links have address budgets of their
/// own too, so flooding an address with registrations never stops its owner from receiving a login
/// code or recovering the account. The budgets live in memory behind a lock.
/// </summary>
/// <param name="options">Limits applied, and the interval that spaces repeated alerts.</param>
/// <param name="smtp">
/// SMTP provider pace and daily limit, which cap the budgets of mail anyone can ask for.
/// </param>
/// <param name="clock">Clock used to obtain consistent application timestamps.</param>
public sealed class EmailSendLimiter(EmailGuardOptions options, SmtpOptions smtp, IClock clock)
{
    private const string TwoFactorPrefix = "2fa:";
    private const string AccessRecoveryPrefix = "reset:";
    private const double HoursPerDay = 24;

    private readonly Lock gate = new();
    private readonly RecipientBudgets recipients = new(options, options.Recipient, clock.UtcNow);
    private readonly RecipientBudgets clients = new(options, options.Client, clock.UtcNow);
    private readonly int anonymousPerDay = options.AnonymousPerDay(smtp.MaxPerDay);
    private readonly Dictionary<EmailKind, TokenBucket> daily = [];
    private readonly (int Burst, int PerHour) anonymousBudget = options.AnonymousBudget(
        smtp.MaxPerMinute
    );

    private readonly LogThrottle anonymousExhaustedAlerts = new(options.AlertInterval);
    private readonly LogThrottle saturationAlerts = new(options.AlertInterval);

    private TokenBucket anonymous = TokenBucket.Full(
        options.AnonymousBudget(smtp.MaxPerMinute).Burst,
        clock.UtcNow
    );

    /// <summary>
    /// Gets how many address budgets the limiter holds; an address counts once for its
    /// second-factor codes, once for its password reset links and once for the rest of its codes.
    /// </summary>
    public int TrackedRecipients => recipients.Count;

    /// <summary>
    /// Checks the anonymous budgets, for the kinds that spend them, then the budget of the client and
    /// then those of the address, and spends one message from each when all of them allow it. A
    /// denial spends nothing, except that a client also pays for what an address refuses. A new
    /// address while <see cref="EmailGuardOptions.MaxTrackedRecipients"/> budgets are held is not
    /// limited on its own.
    /// </summary>
    /// <param name="kind">Email category whose limits are applied.</param>
    /// <param name="address">Recipient address, reduced with <see cref="NormalizeKey"/>.</param>
    /// <param name="client">
    /// Address of the client whose request sends the code, or <see langword="null"/> outside one.
    /// </param>
    /// <returns>
    /// The decision, with <see cref="EmailLimitScope.None"/> when the message was counted, or the
    /// scope that denied it, and the alert to log, if any.
    /// </returns>
    public EmailSendDecision TryConsume(EmailKind kind, string address, IPAddress? client = null)
    {
        var now = clock.UtcNow;
        var twoFactor = kind is EmailKind.TwoFactorCode;
        var key = BudgetPrefix(kind) + NormalizeKey(address);

        lock (gate)
        {
            if (!twoFactor)
            {
                anonymous = anonymous.Refill(now, anonymousBudget.Burst, anonymousBudget.PerHour);
                daily[kind] = daily
                    .GetValueOrDefault(kind, TokenBucket.Full(anonymousPerDay, now))
                    .Refill(now, anonymousPerDay, anonymousPerDay / HoursPerDay);
                if (anonymous.Tokens < 1 || daily[kind].Tokens < 1)
                {
                    return new EmailSendDecision(
                        EmailLimitScope.Global,
                        anonymousExhaustedAlerts.TryEnter(now)
                            ? EmailGuardAlert.GlobalBudgetExhausted
                            : EmailGuardAlert.None
                    );
                }
            }

            if (client is not null && !clients.TrySpend(client.ToString(), now).Allowed)
            {
                return new EmailSendDecision(EmailLimitScope.Client, EmailGuardAlert.None);
            }

            var spend = recipients.TrySpend(key, now);
            if (!spend.Allowed)
            {
                return new EmailSendDecision(EmailLimitScope.Recipient, EmailGuardAlert.None);
            }

            if (!twoFactor)
            {
                anonymous = anonymous.Consume();
                daily[kind] = daily[kind].Consume();
            }

            return new EmailSendDecision(
                EmailLimitScope.None,
                spend.Saturated && saturationAlerts.TryEnter(now)
                    ? EmailGuardAlert.TrackingSaturated
                    : EmailGuardAlert.None
            );
        }
    }

    /// <summary>
    /// Reduces an address to the key of its mailbox, so its aliases share one budget: trimmed and
    /// lower-cased, without a <c>+tag</c> in the local part and, on <c>gmail.com</c> and
    /// <c>googlemail.com</c>, without its dots. A value with nothing before its last <c>@</c> is
    /// only trimmed and lower-cased.
    /// </summary>
    /// <param name="address">Recipient address used as a rate-limit key.</param>
    /// <returns>The normalized key.</returns>
    public static string NormalizeKey(string address)
    {
        var trimmed = address.Trim().ToLowerInvariant();
        var at = trimmed.LastIndexOf('@');
        if (at <= 0)
        {
            return trimmed;
        }

        var local = trimmed[..at];
        var domain = trimmed[(at + 1)..];

        var plus = local.IndexOf('+', StringComparison.Ordinal);
        if (plus >= 0)
        {
            local = local[..plus];
        }

        if (FoldsDots(domain))
        {
            local = local.Replace(".", string.Empty, StringComparison.Ordinal);
        }

        return string.Concat(local, "@", domain);
    }

    private static string BudgetPrefix(EmailKind kind)
    {
        return kind switch
        {
            EmailKind.TwoFactorCode => TwoFactorPrefix,
            EmailKind.AccessRecovery => AccessRecoveryPrefix,
            _ => string.Empty,
        };
    }

    private static bool FoldsDots(string domain)
    {
        return string.Equals(domain, "gmail.com", StringComparison.Ordinal)
            || string.Equals(domain, "googlemail.com", StringComparison.Ordinal);
    }
}
