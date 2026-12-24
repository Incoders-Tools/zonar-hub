using Microsoft.AspNetCore.Builder;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using ZonarHub.Infrastructure.Auth;
using ZonarHub.Infrastructure.Bootstrap;
using ZonarHub.Infrastructure.DemoData;
using ZonarHub.Infrastructure.Persistence.Relational.Repositories.Tenancy;
using ZonarHub.Infrastructure.Time;

namespace ZonarHub.Infrastructure.Persistence.Relational;

/// <summary>
/// <c>dotnet ZonarHub.ApiService.dll --migrate</c>: applies pending migrations with the configured provider and
/// connection string, then creates the configured system administrator (<see cref="SystemAdminBootstrap"/>) and seeds the
/// configured demo tournament (<see cref="DemoDataSeeder"/>) and the configured demo data packs
/// (<see cref="DemoDataPacks"/>), both for development environments only, and exits
/// (0 on success, 1 when the migration fails) without starting the web host. Used as the container start script
/// (api/deploy/start.sh) before the API starts.
/// </summary>
public static class DatabaseMigrationCommand
{
    /// <summary>
    /// The command-line switch that selects the command.
    /// </summary>
    public const string Switch = "--migrate";

    /// <summary>
    /// Whether the process was started to migrate the database.
    /// </summary>
    public static bool IsRequested(IReadOnlyCollection<string> args)
    {
        ArgumentNullException.ThrowIfNull(args);

        return args.Contains(Switch, StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Reads the same configuration as the web host (appsettings for its environment, environment variables,
    /// command line) without building or starting it, and migrates.
    /// </summary>
    public static Task<int> RunAsync(string[] args, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(args);

        var hostArgs = args.Where(arg => !arg.Equals(Switch, StringComparison.OrdinalIgnoreCase)).ToArray();
        var configuration = WebApplication.CreateBuilder(hostArgs).Configuration;

        return RunAsync(configuration, Console.Out, Console.Error, cancellationToken);
    }

    internal static async Task<int> RunAsync(
        IConfiguration configuration,
        TextWriter output,
        TextWriter error,
        CancellationToken cancellationToken)
    {
        try
        {
            var provider = PersistenceExtensions.ResolveRelationalProvider(configuration);
            await using var context = RelationalPersistenceExtensions.CreateDbContext(configuration, provider);

            var pending = (await context.Database.GetPendingMigrationsAsync(cancellationToken)).ToList();
            await context.Database.MigrateAsync(cancellationToken);

            await output.WriteLineAsync(
                $"Database migration completed with {provider.Name}: {pending.Count} migration(s) applied.");

            var bootstrap = new SystemAdminBootstrap(
                new UserRepository(context),
                new EfUnitOfWork(context),
                new PasswordHasher(),
                new SystemClock(TimeProvider.System));
            await bootstrap.RunAsync(configuration, output, error, cancellationToken);
            await DemoDataSeeder.RunAsync(context, configuration, output, error, cancellationToken);
            await DemoDataPacks.RunAsync(context, configuration, output, error, cancellationToken);

            return 0;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // Provider messages name the failing step or host, never the connection string's credentials.
            await error.WriteLineAsync($"Database migration failed: {exception.Message}");
            return 1;
        }
    }
}
