namespace CodigoActivo.API.Security;

/// <summary>
/// Marks an endpoint any account may call whose every request can leave records kept for years,
/// such as the data history of a rating or a signature. Accounts without a staff role share a
/// daily budget across all of them, so none fills the database.
/// </summary>
[AttributeUsage(AttributeTargets.Method, Inherited = false)]
public sealed class LastingWriteAttribute : Attribute;
