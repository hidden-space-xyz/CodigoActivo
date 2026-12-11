using System.Security.Claims;
using AwesomeAssertions;
using CodigoActivo.API.Configuration;
using CodigoActivo.API.Security;
using CodigoActivo.Infrastructure.Security;
using CodigoActivo.UnitTests.TestSupport;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Xunit;

namespace CodigoActivo.UnitTests.API.Configuration;

public sealed class ApiSecurityConfigurationTests
{
    [Fact]
    public void AddApiServicesLeavesOutTheHostedServiceThatLoadsTheKeyRing()
    {
        new ServiceCollection()
            .AddDataProtection()
            .Services.Should()
            .Contain(
                descriptor => IsDataProtectionHostedService(descriptor),
                "Data Protection loads its key ring on start"
            );

        CreateBuilder()
            .Services.Should()
            .NotContain(descriptor => IsDataProtectionHostedService(descriptor));
    }

    [Theory]
    [InlineData(CookieAuthenticationDefaults.AuthenticationScheme)]
    [InlineData(TwoFactorAuthentication.Scheme)]
    public void AddApiServicesProtectsTheCookiesWithTheRootKeyProvider(string scheme)
    {
        using var provider = CreateBuilder().Services.BuildServiceProvider();
        var options = provider
            .GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>()
            .Get(scheme);
        var ticket = new AuthenticationTicket(
            new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", "account")], scheme)),
            scheme
        );

        var cookie = options.TicketDataFormat.Protect(ticket);

        provider
            .GetRequiredService<IDataProtectionProvider>()
            .Should()
            .BeOfType<RootKeyDataProtectionProvider>()
            .And.BeSameAs(options.DataProtectionProvider);
        options
            .TicketDataFormat.Unprotect(cookie)!
            .Principal.FindFirst("sub")!
            .Value.Should()
            .Be("account");
    }

    private static bool IsDataProtectionHostedService(ServiceDescriptor descriptor)
    {
        return descriptor.ServiceType == typeof(IHostedService)
            && descriptor.ImplementationType?.Assembly == typeof(DataProtectionOptions).Assembly;
    }

    private static WebApplicationBuilder CreateBuilder()
    {
        var builder = WebApplication.CreateBuilder(
            new WebApplicationOptions { EnvironmentName = Environments.Development }
        );
        builder.Configuration.AddInMemoryCollection(
            new Dictionary<string, string?>(StringComparer.Ordinal)
            {
                ["SMTP_HOST"] = "smtp.example.test",
                ["SMTP_FROM_ADDRESS"] = "no-reply@example.test",
                ["DATA_PROTECTION_KEY"] = DataProtectionRootKeys.RandomBase64(),
            }
        );
        builder.AddApiServices();
        return builder;
    }
}
