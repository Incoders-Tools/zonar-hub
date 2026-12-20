using Microsoft.Extensions.DependencyInjection;
using ZonarHub.Application.Abstractions;
using ZonarHub.Infrastructure.Persistence.Relational.Repositories.Catalog;

namespace ZonarHub.Infrastructure.Persistence.Relational;

internal static partial class RelationalPersistenceExtensions
{
    static partial void RegisterCatalogRepositories(IServiceCollection services)
    {
        services.AddScoped<ISportRepository, SportRepository>();
        services.AddScoped<IGenderRepository, GenderRepository>();
        services.AddScoped<ICategoryRepository, CategoryRepository>();
        services.AddScoped<IRoleRepository, RoleRepository>();
        services.AddScoped<ITournamentModalityRepository, TournamentModalityRepository>();
        services.AddScoped<ITournamentStatusRepository, TournamentStatusRepository>();
        services.AddScoped<ITournamentRuleRepository, TournamentRuleRepository>();
        services.AddScoped<IEmailTemplateRepository, EmailTemplateRepository>();
        services.AddScoped<ISystemSettingRepository, SystemSettingRepository>();
        services.AddScoped<ISystemPermissionCatalogRepository, SystemPermissionCatalogRepository>();
    }
}
