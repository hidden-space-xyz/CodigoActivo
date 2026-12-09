using AwesomeAssertions;
using CodigoActivo.Application.Files;
using CodigoActivo.Infrastructure.Database.Seeders;
using CodigoActivo.Infrastructure.Files;
using NetVips;
using Xunit;

namespace CodigoActivo.UnitTests.Infrastructure.Seeders;

public sealed class DemoImageGeneratorTests
{
    [Fact]
    public async Task GenerateEncodesAnImageTheUploadProcessorAccepts()
    {
        using var processor = new VipsImageProcessor(new FileUploadOptions());
        await using var content = new MemoryStream(DemoImageGenerator.Generate(Guid.NewGuid()));

        var result = await processor.ProcessAsync(content, TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void GenerateDrawsAGradientAtTheSizeOfTheDemoImages()
    {
        using var image = Image.NewFromBuffer(DemoImageGenerator.Generate(Guid.NewGuid()));
        using var topLeft = image.Crop(0, 0, 1, 1);
        using var bottomRight = image.Crop(image.Width - 1, image.Height - 1, 1, 1);

        image.Width.Should().Be(DemoImageGenerator.Width);
        image.Height.Should().Be(DemoImageGenerator.Height);
        image.Bands.Should().Be(3);
        topLeft.Avg().Should().NotBeApproximately(bottomRight.Avg(), 10);
    }

    [Fact]
    public void GenerateGivesTheSameFileTheSameImage()
    {
        var fileId = Guid.NewGuid();

        DemoImageGenerator.Generate(fileId).Should().Equal(DemoImageGenerator.Generate(fileId));
    }

    [Fact]
    public async Task GenerateLogoEncodesAnImageTheUploadProcessorAccepts()
    {
        using var processor = new VipsImageProcessor(new FileUploadOptions());
        await using var content = new MemoryStream(DemoImageGenerator.GenerateLogo(135));

        var result = await processor.ProcessAsync(content, TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void GenerateLogoKeepsTheTransparentBackgroundOfTheLogo()
    {
        using var image = Image.NewFromBuffer(DemoImageGenerator.GenerateLogo(135));
        using var alpha = image.ExtractBand(3);
        using var corner = alpha.Crop(0, 0, 1, 1);

        image.Width.Should().Be(DemoImageGenerator.LogoSide);
        image.Height.Should().Be(DemoImageGenerator.LogoSide);
        image.Bands.Should().Be(4);
        corner.Avg().Should().Be(0);
        alpha.Max().Should().Be(255);
    }

    [Theory]
    [InlineData(55)]
    [InlineData(135)]
    [InlineData(320)]
    public void GenerateLogoTurnsTheLogoToTheHue(double hue)
    {
        using var image = Image.NewFromBuffer(DemoImageGenerator.GenerateLogo(hue));
        using var color = image.ExtractBand(0, n: 3);
        using var alpha = image.ExtractBand(3);
        using var opaque = alpha.Equal(255);
        using var lab = color.Colourspace(Enums.Interpretation.Lab);
        using var logo = opaque.Ifthenelse(lab, 0);
        using var a = logo.ExtractBand(1);
        using var b = logo.ExtractBand(2);

        var dominantHue = ((Math.Atan2(b.Avg(), a.Avg()) * 180 / Math.PI) + 360) % 360;

        dominantHue.Should().BeApproximately(hue, 5);
    }

    [Fact]
    public void GenerateLogoGivesEachHueItsOwnImage()
    {
        var logo = DemoImageGenerator.GenerateLogo(250);

        logo.Should().Equal(DemoImageGenerator.GenerateLogo(250));
        logo.Should().NotEqual(DemoImageGenerator.GenerateLogo(295));
    }
}
