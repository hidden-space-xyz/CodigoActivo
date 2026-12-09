using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace CodigoActivo.Infrastructure.Database.Context;

/// <summary>
/// Configures the database contexts the same way for the application and for the EF Core tools,
/// so the model the migrations are built from is the model the application runs. Both target the
/// PostgreSQL major every deployment and the integration tests run, so the provider may translate
/// to what that version offers instead of assuming the oldest one it supports, and both share one
/// connection pool whose connections prepare the statements they repeat.
/// </summary>
public static class PostgresContexts
{
    private const int MaxAutoPreparedStatements = 50;

    /// <summary>
    /// Gets the PostgreSQL version the contexts translate for: the major of the <c>postgres</c>
    /// image, raised with it.
    /// </summary>
    internal static Version ServerVersion { get; } = new(19, 0);

    /// <summary>
    /// Points the write context at PostgreSQL with the migrations of this assembly.
    /// </summary>
    /// <param name="options">Options of the write context.</param>
    /// <param name="connectionString">Connection string of the database.</param>
    /// <returns>The same options.</returns>
    public static DbContextOptionsBuilder UseWriteDatabase(
        this DbContextOptionsBuilder options,
        string connectionString
    )
    {
        ArgumentNullException.ThrowIfNull(options);

        return options
            .UseNpgsql(
                PreparingStatements(connectionString),
                npgsql =>
                    npgsql
                        .SetPostgresVersion(ServerVersion)
                        .MigrationsAssembly(typeof(CodigoActivoDbContext).Assembly.FullName)
            )
            .UseSnakeCaseNamingConvention();
    }

    /// <summary>
    /// Points the read context at PostgreSQL without change tracking.
    /// </summary>
    /// <param name="options">Options of the read context.</param>
    /// <param name="connectionString">Connection string of the database.</param>
    /// <returns>The same options.</returns>
    public static DbContextOptionsBuilder UseReadDatabase(
        this DbContextOptionsBuilder options,
        string connectionString
    )
    {
        ArgumentNullException.ThrowIfNull(options);

        return options
            .UseNpgsql(
                PreparingStatements(connectionString),
                npgsql => npgsql.SetPostgresVersion(ServerVersion)
            )
            .UseSnakeCaseNamingConvention()
            .UseQueryTrackingBehavior(QueryTrackingBehavior.NoTracking);
    }

    /// <summary>
    /// Builds the connection string both contexts open their connections with, so they share its
    /// pool. A connection prepares a statement once it has run it five times and keeps up to
    /// <see cref="MaxAutoPreparedStatements"/> prepared, dropping the least recently used, so the
    /// statements EF Core repeats for the pages people open most are parsed once per connection
    /// instead of once per request, and PostgreSQL may reuse their plan. Prepared statements outlive
    /// the return of their connection to the pool; one that a schema change invalidates fails once
    /// and is prepared again.
    /// </summary>
    /// <param name="connectionString">Connection string of the database.</param>
    /// <returns>The connection string of the pool of the contexts.</returns>
    private static string PreparingStatements(string connectionString)
    {
        return new NpgsqlConnectionStringBuilder(connectionString)
        {
            MaxAutoPrepare = MaxAutoPreparedStatements,
        }.ConnectionString;
    }
}
