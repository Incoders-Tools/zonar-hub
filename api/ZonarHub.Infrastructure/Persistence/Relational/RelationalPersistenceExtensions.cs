using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ZonarHub.Application.Abstractions;

namespace ZonarHub.Infrastructure.Persistence.Relational;

/// <summary>
/// Registers the EF Core persistence for one <see cref="IRelationalProvider"/>. Each repository group
/// implements its partial method in its own file, so adding a group never edits this one.
/// </summary>
internal static partial class RelationalPersistenceExtensions
{
    /// <summary>
    /// The name under <c>ConnectionStrings</c> (<c>ConnectionStrings__ZonarHub</c> in the environment).
    /// </summary>
    internal const string ConnectionStringName = "ZonarHub";

    internal static IServiceCollection AddRelationalPersistence(
        this IServiceCollection services,
        IConfiguration configuration,
        IRelationalProvider provider)
    {
        services.AddSingleton(provider);
        services.AddSingleton(provider.ErrorClassifier);
        services.AddDbContext<ZonarHubDbContext>(options =>
            provider.Configure(options, GetRequiredConnectionString(configuration)));
        services.AddScoped<IUnitOfWork, EfUnitOfWork>();

        RegisterCatalogRepositories(services);
        RegisterTenantRepositories(services);
        RegisterVenueAndTournamentRepositories(services);
        RegisterRegistrationRepositories(services);
        RegisterDrawRepositories(services);
        RegisterIntegrationRepositories(services);

        return services;
    }

    /// <summary>
    /// Builds a context outside dependency injection, for the migration command.
    /// </summary>
    internal static ZonarHubDbContext CreateDbContext(IConfiguration configuration, IRelationalProvider provider)
    {
        var options = new DbContextOptionsBuilder<ZonarHubDbContext>();
        provider.Configure(options, GetRequiredConnectionString(configuration));

        return new ZonarHubDbContext(options.Options);
    }

    internal static string GetRequiredConnectionString(IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString(ConnectionStringName);

        return string.IsNullOrWhiteSpace(connectionString)
            ? throw new InvalidOperationException(
                $"ConnectionStrings:{ConnectionStringName} is required when Persistence:Provider is a relational provider.")
            : connectionString;
    }

    /// <summary>Catalog and configuration repositories (T2).</summary>
    static partial void RegisterCatalogRepositories(IServiceCollection services);

    /// <summary>Tenant, organization, user and impersonation repositories (T3).</summary>
    static partial void RegisterTenantRepositories(IServiceCollection services);

    /// <summary>Complex, court and tournament repositories (T4).</summary>
    static partial void RegisterVenueAndTournamentRepositories(IServiceCollection services);

    /// <summary>Player, eligibility profile and registration repositories (T5).</summary>
    static partial void RegisterRegistrationRepositories(IServiceCollection services);

    /// <summary>Tournament draw repositories (T6) and the match schedule store.</summary>
    static partial void RegisterDrawRepositories(IServiceCollection services);

    /// <summary>API key and idempotency stores of the integration API.</summary>
    static partial void RegisterIntegrationRepositories(IServiceCollection services);
}
