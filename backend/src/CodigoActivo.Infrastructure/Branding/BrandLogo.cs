namespace CodigoActivo.Infrastructure.Branding;

/// <summary>
/// Provides the logo of the association, a 256 × 256 PNG with an alpha channel embedded in the
/// assembly, which the emails show and demo mode recolors into the logos of its sponsors.
/// </summary>
internal static class BrandLogo
{
    private const string ResourceName = "CodigoActivo.Infrastructure.Branding.logo-mark.png";

    /// <summary>
    /// Gets the encoded logo, read once from the embedded resource.
    /// </summary>
    internal static byte[] Png { get; } = Read();

    private static byte[] Read()
    {
        using var stream =
            typeof(BrandLogo).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"Missing embedded resource '{ResourceName}'.");

        var buffer = new byte[stream.Length];
        stream.ReadExactly(buffer);
        return buffer;
    }
}
