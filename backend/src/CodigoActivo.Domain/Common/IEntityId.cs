namespace CodigoActivo.Domain.Common;

/// <summary>
/// Typed identifier of one kind of thing the domain names, usually an aggregate, so identifiers of
/// different kinds cannot be mixed up.
/// </summary>
/// <typeparam name="TSelf">The identifier type itself.</typeparam>
public interface IEntityId<TSelf>
    where TSelf : struct, IEntityId<TSelf>
{
    /// <summary>
    /// Gets the underlying identifier.
    /// </summary>
    public Guid Value { get; }

    /// <summary>
    /// Creates a new identifier: a UUIDv7, whose first 48 bits are the current time in
    /// milliseconds and whose other 74 are random, so new rows land at the end of their indexes.
    /// That time only orders the index: it is never read as data, nor is the order of two
    /// identifiers created in the same millisecond.
    /// </summary>
    /// <returns>A new identifier.</returns>
    public static abstract TSelf New();

    /// <summary>
    /// Wraps an existing identifier.
    /// </summary>
    /// <param name="value">Underlying identifier.</param>
    /// <returns>The identifier.</returns>
    public static abstract TSelf From(Guid value);
}
