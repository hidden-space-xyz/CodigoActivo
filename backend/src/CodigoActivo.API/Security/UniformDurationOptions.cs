namespace CodigoActivo.API.Security;

/// <summary>
/// Defines how long the endpoints marked
/// <see cref="CodigoActivo.API.Attributes.UniformDurationAttribute"/> take to answer. Each minimum
/// is well above the longest path of its endpoints. The values are fixed in code.
/// </summary>
public sealed class UniformDurationOptions
{
    /// <summary>
    /// Gets or sets the shortest time to answer, for a few transactions, a rendered email and its
    /// encryption.
    /// </summary>
    public TimeSpan Minimum { get; set; } = TimeSpan.FromMilliseconds(300);

    /// <summary>
    /// Gets or sets the shortest time to answer of an endpoint also marked
    /// <see cref="PasswordHashingAttribute"/>: registration hashes a password and may erase one
    /// whole household and store another.
    /// </summary>
    public TimeSpan PasswordHashingMinimum { get; set; } = TimeSpan.FromSeconds(1);
}
