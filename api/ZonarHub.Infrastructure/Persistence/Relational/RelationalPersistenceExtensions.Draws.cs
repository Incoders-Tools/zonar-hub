using Microsoft.Extensions.DependencyInjection;
using ZonarHub.Application.Abstractions;
using ZonarHub.Infrastructure.Persistence.Relational.Repositories.Draws;

namespace ZonarHub.Infrastructure.Persistence.Relational;

internal static partial class RelationalPersistenceExtensions
{
    static partial void RegisterDrawRepositories(IServiceCollection services)
    {
        services.AddScoped<ITournamentDrawRepository, TournamentDrawRepository>();
        services.AddScoped<ITournamentScheduleRepository, TournamentScheduleRepository>();
    }
}
