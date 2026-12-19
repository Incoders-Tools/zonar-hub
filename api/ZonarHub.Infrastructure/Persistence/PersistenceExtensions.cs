using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ZonarHub.Infrastructure.Persistence.Relational;
using ZonarHub.Infrastructure.Persistence.Relational.PostgreSql;
using ZonarHub.Infrastructure.Persistence.Supabase;

namespace ZonarHub.Infrastructure.Persistence;

/// <summary>
/// Entry point for persistence registration.
/// </summary>
public static class PersistenceExtensions
{
    /// <summary>
    /// Registers the persistence selected by <c>Persistence:Provider</c>: <c>PostgreSql</c> (EF Core) or
    /// <c>Supabase</c> (PostgREST adapter).
    /// </summary>
    public static IServiceCollection AddPersistence(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        return IsSupabase(ReadProvider(configuration))
            ? services.AddSupabasePersistence(configuration)
            : services.AddRelationalPersistence(configuration, ResolveRelationalProvider(configuration));
    }

    /// <summary>
    /// Returns the relational engine selected by <c>Persistence:Provider</c>.
    /// </summary>
    internal static IRelationalProvider ResolveRelationalProvider(IConfiguration configuration)
    {
        var provider = ReadProvider(configuration);

        if (provider.Equals(PersistenceOptions.PostgreSqlProvider, StringComparison.OrdinalIgnoreCase))
        {
            return new PostgreSqlProvider();
        }

        throw new InvalidOperationException(IsSupabase(provider)
            ? $"Persistence provider '{provider}' has no relational database to migrate."
            : $"Unsupported persistence provider: '{provider}'. Supported providers: "
                + $"{PersistenceOptions.PostgreSqlProvider}, {PersistenceOptions.SupabaseProvider}.");
    }

    private static string ReadProvider(IConfiguration configuration) =>
        (configuration
            .GetSection(PersistenceOptions.SectionName)
            .Get<PersistenceOptions>() ?? new PersistenceOptions()).Provider;

    private static bool IsSupabase(string provider) =>
        provider.Equals(PersistenceOptions.SupabaseProvider, StringComparison.OrdinalIgnoreCase);
}
