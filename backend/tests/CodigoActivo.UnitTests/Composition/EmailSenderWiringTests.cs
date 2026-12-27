using AwesomeAssertions;
using CodigoActivo.Application.Abstractions.Email;
using CodigoActivo.Application.Abstractions.Security;
using CodigoActivo.Composition;
using CodigoActivo.Domain.Common;
using CodigoActivo.Infrastructure.Communication;
using CodigoActivo.UnitTests.TestSupport;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using NSubstitute;
using Xunit;

namespace CodigoActivo.UnitTests.Composition;

public sealed class EmailSenderWiringTests
{
    [Fact]
    public void AddCodigoActivoResolvesTheGuardedSenderAndTheRawTransportSeparately()
    {
        using var provider = BuildProvider();

        provider.GetRequiredService<IEmailSender>().Should().BeOfType<ThrottledEmailSender>();
        provider.GetRequiredService<IEmailTransport>().Should().BeOfType<SmtpEmailSender>();
    }

    [Fact]
    public void AddCodigoActivoResolvesOneOutboxSharedByTheSenderAndTheDeliveryWorker()
    {
        using var provider = BuildProvider();

        provider
            .GetRequiredService<IEmailOutbox>()
            .Should()
            .BeSameAs(provider.GetRequiredService<IEmailOutboxStore>())
            .And.BeOfType<EmailOutboxStore>();
        provider
            .GetRequiredService<EmailOutboxSignal>()
            .Should()
            .BeSameAs(provider.GetRequiredService<EmailOutboxSignal>());
        provider
            .GetServices<IHostedService>()
            .Should()
            .ContainSingle(service => service is EmailOutboxDeliveryWorker);
    }

    [Theory]
    [InlineData(null, null, SmtpSecurityMode.StartTls)]
    [InlineData("465", null, SmtpSecurityMode.SslOnConnect)]
    [InlineData("2525", "", SmtpSecurityMode.StartTls)]
    [InlineData("465", "StartTls", SmtpSecurityMode.StartTls)]
    [InlineData("587", "SslOnConnect", SmtpSecurityMode.SslOnConnect)]
    public void AddCodigoActivoSmtpSecurityDefaultsToTheEncryptionOfThePort(
        string? port,
        string? security,
        SmtpSecurityMode expected
    )
    {
        using var provider = BuildProvider(
            new Dictionary<string, string?>(StringComparer.Ordinal)
            {
                ["SMTP_PORT"] = port,
                ["SMTP_SECURITY"] = security,
            }
        );

        provider.GetRequiredService<SmtpOptions>().Security.Should().Be(expected);
    }

    [Theory]
    [InlineData("Tls")]
    [InlineData("99")]
    public void AddCodigoActivoSmtpSecurityNamingNoModeStopsTheStart(string security)
    {
        using var provider = BuildProvider(
            new Dictionary<string, string?>(StringComparer.Ordinal) { ["SMTP_SECURITY"] = security }
        );

        var act = () => provider.GetRequiredService<SmtpOptions>();

        act.Should().Throw<InvalidOperationException>().WithMessage("*SMTP_SECURITY*");
    }

    [Fact]
    public void AddCodigoActivoSmtpSenderNameDefaultsToTheAssociation()
    {
        using var provider = BuildProvider();

        provider.GetRequiredService<SmtpOptions>().FromName.Should().Be(Organization.Name);
    }

    [Theory]
    [InlineData(null, "no-reply@example.test")]
    [InlineData("smtp.example.test", null)]
    [InlineData(null, null)]
    public void AddCodigoActivoSmtpUnconfiguredStopsTheStart(string? host, string? from)
    {
        using var provider = BuildProvider(
            new Dictionary<string, string?>(StringComparer.Ordinal)
            {
                ["SMTP_HOST"] = host,
                ["SMTP_FROM_ADDRESS"] = from,
                ["DATA_PROTECTION_KEY"] = DataProtectionRootKeys.RandomBase64(),
            }
        );

        var act = () => provider.GetRequiredService<SmtpOptions>();

        act.Should()
            .Throw<OptionsValidationException>()
            .WithMessage("*SMTP is not configured*Login codes are delivered by email*");
    }

    private static ServiceProvider BuildProvider(Dictionary<string, string?>? settings = null)
    {
        var values = new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            ["SMTP_HOST"] = "smtp.example.test",
            ["SMTP_FROM_ADDRESS"] = "no-reply@example.test",
            ["DATA_PROTECTION_KEY"] = DataProtectionRootKeys.RandomBase64(),
        };
        foreach (var (key, value) in settings ?? [])
        {
            values[key] = value;
        }

        var configuration = new ConfigurationBuilder().AddInMemoryCollection(values).Build();

        return new ServiceCollection()
            .AddLogging()
            .AddSingleton(Substitute.For<IRequestOrigin>())
            .AddCodigoActivo(configuration)
            .BuildServiceProvider();
    }
}
