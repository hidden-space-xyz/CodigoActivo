using CodigoActivo.Infrastructure.Database.Configurations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CodigoActivo.Infrastructure.Security;

/// <summary>
/// The only row of its table: a payload that opens with nothing but the <c>DATA_PROTECTION_KEY</c>
/// the rest of the database is encrypted under, so a start with another key is noticed. It lives in
/// the database so that every copy of the data carries it.
/// </summary>
public sealed class DataProtectionKeyCheck
{
    /// <summary>
    /// Identifier of the only row.
    /// </summary>
    public const int OnlyId = 1;

    /// <summary>
    /// Gets the identifier, always <see cref="OnlyId"/>.
    /// </summary>
    public int Id { get; init; } = OnlyId;

    /// <summary>
    /// Gets the protected empty payload.
    /// </summary>
    public byte[] Payload { get; init; } = [];
}

/// <summary>
/// Defines the Entity Framework mapping for the key check, which keeps no data history.
/// </summary>
public sealed class DataProtectionKeyCheckConfiguration
    : IEntityTypeConfiguration<DataProtectionKeyCheck>
{
    /// <summary>
    /// Configures the database mapping for the key check.
    /// </summary>
    /// <param name="builder">Entity Framework builder used to configure the mapped type.</param>
    public void Configure(EntityTypeBuilder<DataProtectionKeyCheck> builder)
    {
        builder.ToTable("data_protection_key_check");
        builder.HasNoHistory();
        builder.HasKey(check => check.Id);

        builder.Property(check => check.Id).ValueGeneratedNever();
        builder.Property(check => check.Payload).IsRequired();
    }
}
