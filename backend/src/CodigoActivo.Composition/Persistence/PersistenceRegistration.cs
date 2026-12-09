using CodigoActivo.Application.Abstractions.Persistence;
using CodigoActivo.Application.Abstractions.Querying;
using CodigoActivo.Composition.Configuration;
using CodigoActivo.Infrastructure.Database;
using CodigoActivo.Infrastructure.Database.Context;
using CodigoActivo.Infrastructure.Database.Seeders;
using CodigoActivo.Infrastructure.DataHistory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace CodigoActivo.Composition.Persistence;

/// <summary>
/// Registers the database: the write and read contexts, the unit of work, the recorder of the data
/// history and the seeders. The read context, which holds no state between requests, is leased
/// from a pool of instances; the write context is not, because it takes the data history recorder
/// of its scope.
/// </summary>
internal static class PersistenceRegistration
{
    private const int MaxPoolSize = 90;

    /// <summary>
    /// Adds the database services.
    /// </summary>
    /// <param name="services">Service collection to add to.</param>
    /// <param name="configuration">Configuration of the application.</param>
    /// <returns>The same service collection.</returns>
    public static IServiceCollection AddPersistence(
        this IServiceCollection services,
        IConfiguration configuration
    )
    {
        var connectionString = BuildConnectionString(new Settings(configuration));
        services.AddSingleton<DataHistoryProtector>();
        services.AddScoped<DataHistoryRecorder>();
        services.AddDbContext<CodigoActivoDbContext>(options =>
            options.UseWriteDatabase(connectionString)
        );
        services.AddDbContextPool<CodigoActivoReadDbContext>(options =>
            options.UseReadDatabase(connectionString)
        );

        services.AddScoped<UnitOfWork>();
        services.AddScoped<IUnitOfWork>(provider => provider.GetRequiredService<UnitOfWork>());
        services.AddScoped<IReadStore>(sp => sp.GetRequiredService<CodigoActivoReadDbContext>());
        services.AddSingleton<IQueryExecutor, QueryExecutor>();
        services.AddScoped<DatabaseSeeder>();
        services.AddScoped<InitialAdministratorSeeder>();
        services.AddScoped<DemoDataSeeder>();
        services.AddScoped<DemoDataHistorySeeder>();
        services.AddScoped<DemoLogSeeder>();
        return services;
    }

    /// <summary>
    /// Builds the connection string of the application database from the flat <c>POSTGRES_*</c>
    /// settings; every one but the password has a local development default. The database
    /// authenticates with a password, so GSS encryption is disabled: negotiating it needs the
    /// Kerberos library, which the chiseled runtime image does not include. The pool
    /// opens at most <see cref="MaxPoolSize"/> connections, so with the three of the log pool they
    /// stay under PostgreSQL's default of 100, which the account, a superuser, may use in full, and
    /// leave a few for administration.
    /// </summary>
    /// <param name="settings">Settings of the application.</param>
    /// <returns>The connection string.</returns>
    internal static string BuildConnectionString(Settings settings)
    {
        return new NpgsqlConnectionStringBuilder
        {
            Host = settings.Text("POSTGRES_HOST", "localhost"),
            Port = settings.PositiveInt("POSTGRES_PORT", 5432),
            Database = settings.Text("POSTGRES_DB", "codigoactivo"),
            Username = settings.Text("POSTGRES_USER", "codigoactivo"),
            Password = settings.Verbatim("POSTGRES_PASSWORD"),
            GssEncryptionMode = GssEncryptionMode.Disable,
            MaxPoolSize = MaxPoolSize,
        }.ConnectionString;
    }
}
