using Microsoft.Extensions.DependencyInjection;
using ZonarHub.Application.Abstractions;
using ZonarHub.Infrastructure.Persistence.Relational.Repositories.VenueAndTournament;

namespace ZonarHub.Infrastructure.Persistence.Relational;

internal static partial class RelationalPersistenceExtensions
{
    static partial void RegisterVenueAndTournamentRepositories(IServiceCollection services)
    {
        services.AddScoped<IComplexRepository, ComplexRepository>();
        services.AddScoped<ICourtRepository, CourtRepository>();
        services.AddScoped<ITournamentRepository, TournamentRepository>();
        services.AddScoped<ITournamentAdminRepository, TournamentAdminRepository>();
        services.AddScoped<IPublicTournamentReadRepository, PublicTournamentReadRepository>();
    }
}
