using AwesomeAssertions;
using CodigoActivo.Composition;
using CodigoActivo.Composition.Configuration;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CodigoActivo.UnitTests.Composition;

public sealed class ProductionConfigurationTests
{
    [Fact]
    public void ValidateSafeConfigurationDoesNotThrow()
    {
        var act = () => ProductionConfiguration.Validate(BuildConfiguration());

        act.Should().NotThrow();
    }

    [Fact]
    public void ValidateDemoModeInProductionDoesNotThrow()
    {
        var config = BuildConfiguration(new KeyValuePair<string, string?>("DEMO_MODE", "true"));

        var act = () => ProductionConfiguration.Validate(config);

        act.Should().NotThrow();
    }

    [Theory]
    [InlineData("SMTP_SECURITY", null)]
    [InlineData("SMTP_SECURITY", " ")]
    [InlineData("SMTP_SECURITY", "SslOnConnect")]
    public void ValidateOptionalSmtpSettingDoesNotThrow(string key, string? value)
    {
        var config = BuildConfiguration(new KeyValuePair<string, string?>(key, value));

        var act = () => ProductionConfiguration.Validate(config);

        act.Should().NotThrow();
    }

    [Theory]
    [InlineData("POSTGRES_PASSWORD", "short", "POSTGRES_PASSWORD")]
    [InlineData("POSTGRES_PASSWORD", null, "POSTGRES_PASSWORD")]
    [InlineData("APP_BASE_URL", "https://example.org", "APP_BASE_URL")]
    [InlineData("APP_BASE_URL", "https://app.test", "APP_BASE_URL")]
    [InlineData("APP_BASE_URL", "https://192.168.1.20", "APP_BASE_URL")]
    [InlineData("SMTP_SECURITY", "None", "SMTP_SECURITY")]
    [InlineData("SMTP_SECURITY", "Auto", "SMTP_SECURITY")]
    [InlineData("SMTP_HOST", "bad host", "SMTP_HOST")]
    [InlineData("SMTP_HOST", null, "SMTP_HOST")]
    [InlineData("SMTP_HOST", " ", "SMTP_HOST")]
    [InlineData("SMTP_FROM_ADDRESS", "Sender <sender@app.test>", "SMTP_FROM_ADDRESS")]
    [InlineData("SMTP_FROM_ADDRESS", null, "SMTP_FROM_ADDRESS")]
    [InlineData("SMTP_FROM_ADDRESS", "not an address", "SMTP_FROM_ADDRESS")]
    [InlineData("SMTP_USERNAME", "mailer", "SMTP_USERNAME")]
    [InlineData("SMTP_PASSWORD", "secret", "SMTP_PASSWORD")]
    [InlineData("LEGAL_NAME", " ", "LEGAL_NAME")]
    [InlineData("LEGAL_TAX_ID", "", "LEGAL_TAX_ID")]
    [InlineData("LEGAL_ADDRESS", " ", "LEGAL_ADDRESS")]
    [InlineData("LEGAL_REGISTRY", "", "LEGAL_REGISTRY")]
    [InlineData("LEGAL_EMAIL", " ", "LEGAL_EMAIL")]
    public void ValidateUnsafeConfigurationThrows(string key, string? value, string expectedMessage)
    {
        var config = BuildConfiguration(new KeyValuePair<string, string?>(key, value));

        var act = () => ProductionConfiguration.Validate(config);

        act.Should().Throw<InvalidOperationException>().WithMessage($"*{expectedMessage}*");
    }

    [Fact]
    public void ValidatePlainHttpBaseUrlThrows()
    {
        var plainHttp = new UriBuilder(Uri.UriSchemeHttp, "codigoactivo.es").Uri.ToString();
        var config = BuildConfiguration(
            new KeyValuePair<string, string?>("APP_BASE_URL", plainHttp)
        );

        var act = () => ProductionConfiguration.Validate(config);

        act.Should().Throw<InvalidOperationException>().WithMessage("*APP_BASE_URL*");
    }

    [Fact]
    public void AddCodigoActivoProductionUnsafeConfigurationStopsTheRegistration()
    {
        var config = BuildConfiguration(
            new KeyValuePair<string, string?>("POSTGRES_PASSWORD", "short")
        );

        var act = () => new ServiceCollection().AddCodigoActivo(config, production: true);

        act.Should().Throw<InvalidOperationException>().WithMessage("*POSTGRES_PASSWORD*");
    }

    private static IConfiguration BuildConfiguration(
        KeyValuePair<string, string?>? replacement = null
    )
    {
        var values = new Dictionary<string, string?>
        {
            ["DEMO_MODE"] = "false",
            ["POSTGRES_PASSWORD"] = "a-strong-32-character-db-password",
            ["APP_BASE_URL"] = "https://codigoactivo.es",
            ["SMTP_SECURITY"] = "StartTls",
            ["SMTP_HOST"] = "smtp.app.test",
            ["SMTP_FROM_ADDRESS"] = "sender@app.test",
            ["SMTP_USERNAME"] = string.Empty,
            ["SMTP_PASSWORD"] = string.Empty,
            ["LEGAL_NAME"] = "Asociación Código Activo",
            ["LEGAL_TAX_ID"] = "G24000000",
            ["LEGAL_ADDRESS"] = "Calle Ejemplo 1, 24001 León",
            ["LEGAL_REGISTRY"] = "Registro de Asociaciones de Castilla y León, n.º 0000",
            ["LEGAL_EMAIL"] = "contacto@codigoactivo.es",
        };
        if (replacement is { } item)
        {
            values[item.Key] = item.Value;
        }

        return new ConfigurationBuilder().AddInMemoryCollection(values).Build();
    }
}
