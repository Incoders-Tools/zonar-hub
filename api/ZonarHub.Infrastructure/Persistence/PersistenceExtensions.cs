using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ZonarHub.Infrastructure.Persistence.Relational;
using ZonarHub.Infrastructure.Persistence.Relational.PostgreSql;

namespace ZonarHub.Infrastructure.Persistence;

/// <summary>
/// Entry point for persistence registration.
/// </summary>
public static class PersistenceExtensions
{
    /// <summary>
    /// Registers the EF Core persistence on the relational engine selected by <c>Persistence:Provider</c>.
    /// </summary>
    public static IServiceCollection AddPersistence(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        return services.AddRelationalPersistence(configuration, ResolveRelationalProvider(configuration));
    }

    /// <summary>
    /// Returns the relational engine selected by <c>Persistence:Provider</c>.
    /// </summary>
    internal static IRelationalProvider ResolveRelationalProvider(IConfiguration configuration)
    {
        var provider = (configuration
            .GetSection(PersistenceOptions.SectionName)
            .Get<PersistenceOptions>() ?? new PersistenceOptions()).Provider;

        if (provider.Equals(PersistenceOptions.PostgreSqlProvider, StringComparison.OrdinalIgnoreCase))
        {
            return new PostgreSqlProvider();
        }

        throw new InvalidOperationException(
            $"Unsupported persistence provider: '{provider}'. Supported providers: {PersistenceOptions.PostgreSqlProvider}.");
    }
}
