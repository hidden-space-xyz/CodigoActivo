namespace CodigoActivo.Application.Abstractions.Messaging;

/// <summary>
/// Marks a command that answers the same whether an account exists but works longer when it does,
/// such as asking for a password reset. It never answers before
/// <see cref="UniformDurationOptions.Minimum"/>, so its duration does not tell either.
/// </summary>
public interface IUniformDurationCommand;

/// <summary>
/// Defines how long the commands marked <see cref="IUniformDurationCommand"/> take.
/// </summary>
public sealed class UniformDurationOptions
{
    /// <summary>
    /// Gets or sets the shortest time to answer, well above what the longest path needs: a few
    /// transactions, a rendered email and its encryption.
    /// </summary>
    public TimeSpan Minimum { get; set; } = TimeSpan.FromMilliseconds(300);
}
