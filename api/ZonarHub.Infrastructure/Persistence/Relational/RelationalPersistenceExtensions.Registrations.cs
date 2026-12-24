using Microsoft.Extensions.DependencyInjection;
using ZonarHub.Application.Abstractions;
using ZonarHub.Infrastructure.Persistence.Relational.Repositories.Registrations;

namespace ZonarHub.Infrastructure.Persistence.Relational;

internal static partial class RelationalPersistenceExtensions
{
    static partial void RegisterRegistrationRepositories(IServiceCollection services)
    {
        services.AddScoped<IPlayerRepository, PlayerRepository>();
        services.AddScoped<ITeamRepository, TeamRepository>();
        services.AddScoped<IEligibilityProfileRepository, EligibilityProfileRepository>();
        services.AddScoped<ITournamentRegistrationRepository, TournamentRegistrationRepository>();
        services.AddScoped<IRegistrationReadRepository, RegistrationReadRepository>();
    }
}
