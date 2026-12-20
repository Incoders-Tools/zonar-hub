using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ZonarHub.Application.Abstractions;
using ZonarHub.Infrastructure.Persistence;
using ZonarHub.Infrastructure.Persistence.Relational.Repositories.VenueAndTournament;

namespace ZonarHub.Tests.Infrastructure.Persistence.Relational.Repositories.VenueAndTournament;

/// <summary>
/// With <c>Persistence:Provider=PostgreSql</c> every venue and tournament port resolves to its EF Core repository,
/// one instance per scope.
/// </summary>
public sealed class VenueAndTournamentRegistrationTests
{
    [Theory]
    [InlineData(typeof(IComplexRepository), typeof(ComplexRepository))]
    [InlineData(typeof(ICourtRepository), typeof(CourtRepository))]
    [InlineData(typeof(ITournamentRepository), typeof(TournamentRepository))]
    [InlineData(typeof(ITournamentAdminRepository), typeof(TournamentAdminRepository))]
    [InlineData(typeof(IPublicTournamentReadRepository), typeof(PublicTournamentReadRepository))]
    public void PostgreSql_ResolvesThePortToItsScopedEfCoreRepository(Type port, Type implementation)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Persistence:Provider"] = "PostgreSql",
                ["ConnectionStrings:ZonarHub"] = "Host=db.example.test;Database=zonarhub;Username=app",
            })
            .Build();
        var services = new ServiceCollection().AddPersistence(configuration);
        services.AddSingleton<IClock>(new VenueData.FixedClock(VenueData.Now));
        using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
        using var scope = provider.CreateScope();
        using var otherScope = provider.CreateScope();

        var resolved = scope.ServiceProvider.GetRequiredService(port);

        Assert.IsType(implementation, resolved);
        Assert.Same(resolved, scope.ServiceProvider.GetRequiredService(port));
        Assert.NotSame(resolved, otherScope.ServiceProvider.GetRequiredService(port));
    }
}
