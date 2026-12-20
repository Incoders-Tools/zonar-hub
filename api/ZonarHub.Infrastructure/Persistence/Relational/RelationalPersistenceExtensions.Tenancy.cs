using Microsoft.Extensions.DependencyInjection;
using ZonarHub.Application.Abstractions;
using ZonarHub.Infrastructure.Persistence.Relational.Repositories.Tenancy;

namespace ZonarHub.Infrastructure.Persistence.Relational;

internal static partial class RelationalPersistenceExtensions
{
    static partial void RegisterTenantRepositories(IServiceCollection services)
    {
        services.AddScoped<ITenantRepository, TenantRepository>();
        services.AddScoped<ITenantSportRepository, TenantSportRepository>();
        services.AddScoped<IOrganizationRepository, OrganizationRepository>();
        services.AddScoped<IOrganizationSportRepository, OrganizationSportRepository>();
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IUserOrganizationAssignmentRepository, UserOrganizationAssignmentRepository>();
        services.AddScoped<IUserOrganizationPermissionRepository, UserOrganizationPermissionRepository>();
        services.AddScoped<IImpersonationSessionStore, ImpersonationSessionStore>();
    }
}
