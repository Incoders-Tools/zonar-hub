using Microsoft.Extensions.DependencyInjection;
using ZonarHub.Application.Abstractions;
using ZonarHub.Infrastructure.Persistence.Relational.Repositories.Integrations;

namespace ZonarHub.Infrastructure.Persistence.Relational;

internal static partial class RelationalPersistenceExtensions
{
    static partial void RegisterIntegrationRepositories(IServiceCollection services)
    {
        services.AddScoped<IApiKeyRepository, ApiKeyRepository>();
        services.AddScoped<IIntegrationIdempotencyStore, IntegrationIdempotencyStore>();
    }
}
