using CodigoActivo.API.Errors;
using CodigoActivo.API.Extensions;
using CodigoActivo.API.Security;
using CodigoActivo.Application.Abstractions.Auditing;
using CodigoActivo.Application.Accounts.SecondFactor;
using CodigoActivo.Application.Accounts.Sessions;
using CodigoActivo.Application.Common.Messaging;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;

namespace CodigoActivo.API.Configuration;

internal static class ApiSecurityConfiguration
{
    internal static void AddApiSecurity(this WebApplicationBuilder builder)
    {
        AddAntiforgery(builder);
        AddAuthentication(builder);
        AddAuthorization(builder.Services);
        RemoveKeyRingLoader(builder.Services);
    }

    private static void RemoveKeyRingLoader(IServiceCollection services)
    {
        foreach (var loader in services.Where(IsKeyRingLoader).ToList())
        {
            services.Remove(loader);
        }
    }

    private static bool IsKeyRingLoader(ServiceDescriptor descriptor)
    {
        return descriptor.ServiceType == typeof(IHostedService)
            && descriptor.ImplementationType?.Assembly == typeof(DataProtectionOptions).Assembly;
    }

    private static void AddAntiforgery(WebApplicationBuilder builder)
    {
        builder.Services.AddAntiforgery(options =>
        {
            options.HeaderName = "X-CSRF-TOKEN";
            options.SuppressXFrameOptionsHeader = true;
            ApplyCookiePolicy(options.Cookie, builder.Environment, "CodigoActivo.Csrf");
        });
    }

    private static void ApplyCookiePolicy(
        CookieBuilder cookie,
        IHostEnvironment environment,
        string name
    )
    {
        cookie.Name = environment.IsProduction() ? "__Host-" + name : name;
        cookie.HttpOnly = true;
        cookie.Path = "/";
        cookie.SecurePolicy = environment.IsDevelopment()
            ? CookieSecurePolicy.SameAsRequest
            : CookieSecurePolicy.Always;
        cookie.SameSite = SameSiteMode.Lax;
    }

    private static void AddAuthentication(WebApplicationBuilder builder)
    {
        builder.Services.AddSingleton<AccessDeniedThrottle>();
        builder
            .Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
            .AddCookie(options =>
            {
                ApplyCookiePolicy(options.Cookie, builder.Environment, "CodigoActivo.Session");
                options.SlidingExpiration = false;

                options.Events.OnRedirectToLogin = context =>
                    context.HttpContext.WriteApiErrorAsync(
                        ApiError.Unauthorized(ErrorCode.AuthenticationRequired)
                    );
                options.Events.OnRedirectToAccessDenied = context =>
                {
                    var services = context.HttpContext.RequestServices;
                    if (
                        context.HttpContext.User.GetUserId() is { } userId
                        && services.GetRequiredService<AccessDeniedThrottle>().TryEnter(userId)
                    )
                    {
                        services
                            .GetRequiredService<AuditWriter>()
                            .Write(
                                new AuditDraft(AuditAction.AccessDenied, AuditOutcome.Rejected)
                                {
                                    ErrorCode = nameof(ErrorCode.AccessDenied),
                                }
                            );
                    }

                    return context.HttpContext.WriteApiErrorAsync(
                        ApiError.Forbidden(ErrorCode.AccessDenied)
                    );
                };
                options.Events.OnValidatePrincipal = context =>
                    context
                        .HttpContext.RequestServices.GetRequiredService<SessionTicketValidator>()
                        .ValidateAsync(context);
            })
            .AddCookie(TwoFactorAuthentication.Scheme, options =>
            {
                ApplyCookiePolicy(options.Cookie, builder.Environment, "CodigoActivo.TwoFactor");
                options.SlidingExpiration = false;

                options.Events.OnRedirectToLogin = context =>
                    context.HttpContext.WriteApiErrorAsync(
                        ApiError.Unauthorized(ErrorCode.TwoFactorChallengeExpired)
                    );
                options.Events.OnRedirectToAccessDenied = context =>
                    context.HttpContext.WriteApiErrorAsync(
                        ApiError.Forbidden(ErrorCode.AccessDenied)
                    );
                options.Events.OnValidatePrincipal = context =>
                    context
                        .HttpContext.RequestServices.GetRequiredService<TwoFactorTicketValidator>()
                        .ValidateAsync(context);
            });

        builder
            .Services.AddOptions<CookieAuthenticationOptions>(
                CookieAuthenticationDefaults.AuthenticationScheme
            )
            .Configure<SessionLifetimeOptions>(
                (options, session) => options.ExpireTimeSpan = session.Lifetime
            );

        builder
            .Services.AddOptions<CookieAuthenticationOptions>(TwoFactorAuthentication.Scheme)
            .Configure<TwoFactorOptions>(
                (options, twoFactor) => options.ExpireTimeSpan = twoFactor.ChallengeLifetime
            );
    }

    private static void AddAuthorization(IServiceCollection services)
    {
        services
            .AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
    }
}
