using AwesomeAssertions;
using CodigoActivo.Composition;
using CodigoActivo.Composition.Accounts;
using CodigoActivo.Infrastructure.Communication;
using CodigoActivo.Infrastructure.Security;
using CodigoActivo.UnitTests.TestSupport;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using NSubstitute;
using Xunit;

namespace CodigoActivo.UnitTests.Composition;

public sealed class StartupInitializationTests
{
    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("smtp")]
    public async Task ValidateConfigurationAsyncSmtpPortBelowOneStopsTheStart(string port)
    {
        using var provider = BuildProvider(("SMTP_PORT", port));

        var act = () => provider.ValidateConfigurationAsync(TestContext.Current.CancellationToken);

        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("*SMTP_PORT*");
    }

    [Fact]
    public async Task ValidateConfigurationAsyncSmtpPortAboveTheHighestStopsTheStart()
    {
        using var provider = BuildProvider(("SMTP_PORT", "65536"));

        var act = () => provider.ValidateConfigurationAsync(TestContext.Current.CancellationToken);

        await act.Should().ThrowAsync<OptionsValidationException>().WithMessage("*SMTP_PORT*");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("yes")]
    public async Task ValidateConfigurationAsyncInvalidDemoModeStopsTheStart(string? demoMode)
    {
        using var provider = BuildProvider(("DEMO_MODE", demoMode));

        var act = () => provider.ValidateConfigurationAsync(TestContext.Current.CancellationToken);

        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("*DEMO_MODE*");
    }

    [Fact]
    public async Task ValidateConfigurationAsyncHighestSmtpPortIsAccepted()
    {
        using var provider = BuildProvider(("SMTP_PORT", "65535"));

        var act = () => provider.ValidateConfigurationAsync(TestContext.Current.CancellationToken);

        await act.Should().NotThrowAsync();
        provider.GetRequiredService<SmtpOptions>().Port.Should().Be(65_535);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA=")]
    public async Task ValidateConfigurationAsyncUnusableDataProtectionKeyStopsTheStart(string? key)
    {
        using var provider = BuildProvider(("DATA_PROTECTION_KEY", key));

        var act = () => provider.ValidateConfigurationAsync(TestContext.Current.CancellationToken);

        await act.Should()
            .ThrowAsync<InvalidOperationException>()
            .WithMessage("*DATA_PROTECTION_KEY*");
    }

    [Fact]
    public async Task ValidateConfigurationAsyncUnusablePreviousDataProtectionKeyStopsTheStart()
    {
        using var provider = BuildProvider(("DATA_PROTECTION_KEY_PREVIOUS", "not-a-key"));

        var act = () => provider.ValidateConfigurationAsync(TestContext.Current.CancellationToken);

        await act.Should()
            .ThrowAsync<InvalidOperationException>()
            .WithMessage("*DATA_PROTECTION_KEY_PREVIOUS*");
    }

    [Theory]
    [InlineData("", false)]
    [InlineData("AAECAwQFBgcICQoLDA0ODxAREhMUFRYXGBkaGxwdHh8=", true)]
    public async Task ValidateConfigurationAsyncEmptyOrUsablePreviousDataProtectionKeyIsAccepted(
        string key,
        bool configured
    )
    {
        using var provider = BuildProvider(("DATA_PROTECTION_KEY_PREVIOUS", key));

        var act = () => provider.ValidateConfigurationAsync(TestContext.Current.CancellationToken);

        await act.Should().NotThrowAsync();
        (provider.GetRequiredService<PreviousDataProtectionKey>().RootKey is not null)
            .Should()
            .Be(configured);
    }

    [Theory]
    [InlineData("true", true)]
    [InlineData("false", false)]
    public void LockDeploymentModeDevelopmentOutsideAContainerReturnsTheConfiguredMode(
        string demoMode,
        bool expected
    )
    {
        using var provider = BuildProvider(("DEMO_MODE", demoMode));

        provider.LockDeploymentMode().Should().Be(expected);
    }

    [Theory]
    [InlineData(null, "")]
    [InlineData("  admin@app.test  ", "admin@app.test")]
    public void AddCodigoActivoInitialAdministratorEmailComesFromTheBootstrapSetting(
        string? value,
        string expected
    )
    {
        using var provider = BuildProvider(("BOOTSTRAP_ADMIN_EMAIL", value));

        provider.GetRequiredService<InitialAdministratorOptions>().Email.Should().Be(expected);
    }

    private static ServiceProvider BuildProvider((string Key, string? Value) setting)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>(StringComparer.Ordinal)
                {
                    ["SMTP_HOST"] = "smtp.app.test",
                    ["SMTP_FROM_ADDRESS"] = "sender@app.test",
                    ["DEMO_MODE"] = "false",
                    ["DATA_PROTECTION_KEY"] = DataProtectionRootKeys.RandomBase64(),
                    [setting.Key] = setting.Value,
                }
            )
            .Build();
        var environment = Substitute.For<IHostEnvironment>();
        environment.EnvironmentName.Returns(Environments.Development);

        return new ServiceCollection()
            .AddLogging()
            .AddSingleton<IConfiguration>(configuration)
            .AddSingleton(environment)
            .AddCodigoActivo(configuration)
            .BuildServiceProvider();
    }
}
