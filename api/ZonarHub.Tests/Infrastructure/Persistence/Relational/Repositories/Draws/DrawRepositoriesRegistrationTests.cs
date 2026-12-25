using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ZonarHub.Application.Abstractions;
using ZonarHub.Infrastructure.Persistence;
using ZonarHub.Infrastructure.Persistence.Relational.Repositories.Draws;
using ZonarHub.Tests.Infrastructure.Persistence.Relational.Repositories.VenueAndTournament;

namespace ZonarHub.Tests.Infrastructure.Persistence.Relational.Repositories.Draws;

/// <summary>
/// With <c>Persistence:Provider=PostgreSql</c> the draw and match schedule ports resolve to their EF Core repositories,
/// one instance per scope.
/// </summary>
public sealed class DrawRepositoriesRegistrationTests
{
    [Theory]
    [InlineData(typeof(ITournamentDrawRepository), typeof(TournamentDrawRepository))]
    [InlineData(typeof(ITournamentScheduleRepository), typeof(TournamentScheduleRepository))]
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
