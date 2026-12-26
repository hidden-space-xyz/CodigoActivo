using CodigoActivo.Composition.Accounts;
using CodigoActivo.Composition.Platform;
using CodigoActivo.Infrastructure.Database.Context;
using CodigoActivo.Infrastructure.Database.Seeders;
using CodigoActivo.Infrastructure.Logs;
using CodigoActivo.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CodigoActivo.Composition;

/// <summary>
/// Runs the start-up steps from a service scope: the configuration and deployment mode checks,
/// schema migrations, the check and rotation of <c>DATA_PROTECTION_KEY</c>, log table maintenance,
/// catalog seeding, the initial administrator,
/// the deployment mode lock and the optional demo data, data history and log history.
/// </summary>
public static class StartupInitialization
{
    /// <summary>
    /// Checks every setting validated at start, <c>DATA_PROTECTION_KEY</c> and
    /// <c>DATA_PROTECTION_KEY_PREVIOUS</c> included, so an unusable value stops the start before any
    /// other step changes state.
    /// </summary>
    /// <param name="services">Service provider.</param>
    /// <param name="ct">Cancellation token used to stop the asynchronous operation.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    public static async Task ValidateConfigurationAsync(
        this IServiceProvider services,
        CancellationToken ct
    )
    {
        await services.GetRequiredService<IAsyncStartupValidator>().ValidateAsync(ct);
        services.GetRequiredService<DataProtectionRootKey>();
        services.GetRequiredService<PreviousDataProtectionKey>();
    }

    /// <summary>
    /// Checks the configured deployment mode against the one this deployment started with, writing
    /// nothing, so a start with the other mode stops before any other step changes state.
    /// </summary>
    /// <param name="services">Service provider.</param>
    public static void CheckDeploymentMode(this IServiceProvider services)
    {
        services
            .GetRequiredService<DeploymentModeLock>()
            .Check(
                services.GetRequiredService<DeploymentModeOptions>().Demo,
                services.GetRequiredService<IConfiguration>(),
                services.GetRequiredService<IHostEnvironment>()
            );
    }

    /// <summary>
    /// Keeps the configured deployment mode for the next starts, checking it against the one this
    /// deployment started with.
    /// </summary>
    /// <param name="services">Service provider.</param>
    /// <returns><see langword="true"/> when the deployment runs in demo mode.</returns>
    public static bool LockDeploymentMode(this IServiceProvider services)
    {
        var demoMode = services.GetRequiredService<DeploymentModeOptions>().Demo;
        services
            .GetRequiredService<DeploymentModeLock>()
            .Lock(
                demoMode,
                services.GetRequiredService<IConfiguration>(),
                services.GetRequiredService<IHostEnvironment>()
            );
        return demoMode;
    }

    /// <summary>
    /// Applies every pending schema migration.
    /// </summary>
    /// <param name="services">Scoped service provider.</param>
    /// <param name="ct">Cancellation token used to stop the asynchronous operation.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    public static Task MigrateDatabaseAsync(this IServiceProvider services, CancellationToken ct)
    {
        return services.GetRequiredService<CodigoActivoDbContext>().Database.MigrateAsync(ct);
    }

    /// <summary>
    /// Stops the start when the database is encrypted under another <c>DATA_PROTECTION_KEY</c>, or
    /// rotates it when that key is the configured <c>DATA_PROTECTION_KEY_PREVIOUS</c>.
    /// </summary>
    /// <param name="services">Scoped service provider.</param>
    /// <param name="ct">Cancellation token used to stop the asynchronous operation.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    public static Task ApplyDataProtectionKeyAsync(
        this IServiceProvider services,
        CancellationToken ct
    )
    {
        return services.GetRequiredService<DataProtectionKeyRotation>().ApplyAsync(ct);
    }

    /// <summary>
    /// Prepares the partitions of the log tables and removes the expired entries. A failure is
    /// logged and does not stop the start: nothing else depends on the log tables.
    /// </summary>
    /// <param name="services">Scoped service provider.</param>
    /// <param name="ct">Cancellation token used to stop the asynchronous operation.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    public static Task MaintainLogTablesAsync(this IServiceProvider services, CancellationToken ct)
    {
        return services
            .GetRequiredService<LogPartitionMaintainer>()
            .TryMaintainAsync(services.GetRequiredService<ILogger<LogPartitionMaintainer>>(), ct);
    }

    /// <summary>
    /// Seeds the catalogs the application relies on.
    /// </summary>
    /// <param name="services">Scoped service provider.</param>
    /// <param name="ct">Cancellation token used to stop the asynchronous operation.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    public static Task SeedCatalogsAsync(this IServiceProvider services, CancellationToken ct)
    {
        return services.GetRequiredService<DatabaseSeeder>().SeedAsync(ct);
    }

    /// <summary>
    /// Creates the initial administrator when the user table is empty, or checks it exists; a
    /// database with users but without it stops the start.
    /// </summary>
    /// <param name="services">Scoped service provider.</param>
    /// <param name="ct">Cancellation token used to stop the asynchronous operation.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    public static Task SeedInitialAdministratorAsync(
        this IServiceProvider services,
        CancellationToken ct
    )
    {
        return services
            .GetRequiredService<InitialAdministratorSeeder>()
            .SeedAsync(services.GetRequiredService<InitialAdministratorOptions>().Email, ct);
    }

    /// <summary>
    /// Adds the demo data unless the first demo account already exists, so it adds everything or
    /// nothing, and a registration that waits for its verification unless one is waiting already,
    /// since the scheduled purge erases it.
    /// </summary>
    /// <param name="services">Scoped service provider.</param>
    /// <param name="ct">Cancellation token used to stop the asynchronous operation.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    public static Task SeedDemoDataAsync(this IServiceProvider services, CancellationToken ct)
    {
        return services.GetRequiredService<DemoDataSeeder>().SeedAsync(ct);
    }

    /// <summary>
    /// Replays the changes and erasures of personal data of demo mode when the data history holds
    /// nothing about the former demo accounts, so the blocked data have something to consult.
    /// </summary>
    /// <param name="services">Scoped service provider.</param>
    /// <param name="ct">Cancellation token used to stop the asynchronous operation.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    public static Task SeedDemoDataHistoryAsync(
        this IServiceProvider services,
        CancellationToken ct
    )
    {
        return services.GetRequiredService<DemoDataHistorySeeder>().SeedAsync(ct);
    }

    /// <summary>
    /// Adds the invented diagnostic and audit history of demo mode unless the audit log already
    /// holds an entry of a demo account within the diagnostic retention, so a later start writes a
    /// new history once the previous one has expired. A failure is logged and does not stop the
    /// start.
    /// </summary>
    /// <param name="services">Scoped service provider.</param>
    /// <param name="ct">Cancellation token used to stop the asynchronous operation.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    public static Task SeedDemoLogsAsync(this IServiceProvider services, CancellationToken ct)
    {
        return services.GetRequiredService<DemoLogSeeder>().SeedAsync(ct);
    }
}
