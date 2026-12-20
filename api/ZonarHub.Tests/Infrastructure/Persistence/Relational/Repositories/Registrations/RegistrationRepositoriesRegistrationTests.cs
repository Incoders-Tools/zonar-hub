using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ZonarHub.Application.Abstractions;
using ZonarHub.Infrastructure.Persistence;
using ZonarHub.Infrastructure.Persistence.Relational.Repositories.Registrations;
using ZonarHub.Tests.Common;

namespace ZonarHub.Tests.Infrastructure.Persistence.Relational.Repositories.Registrations;

/// <summary>The PostgreSql provider resolves every player, eligibility and registration port to its EF Core store, per scope.</summary>
public sealed class RegistrationRepositoriesRegistrationTests
{
    [Fact]
    public void PostgreSql_ResolvesEveryRegistrationPort_ToItsScopedEfCoreStore()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Persistence:Provider"] = "PostgreSql",
                ["ConnectionStrings:ZonarHub"] = "Host=db.example.test;Database=zonarhub;Username=app",
            })
            .Build();
        using var services = new ServiceCollection()
            .AddSingleton<IClock>(new TestClock(DateTime.UtcNow))
            .AddPersistence(configuration)
            .BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
        using var scope = services.CreateScope();
        using var otherScope = services.CreateScope();

        Assert.IsType<PlayerRepository>(scope.ServiceProvider.GetRequiredService<IPlayerRepository>());
        Assert.IsType<EligibilityProfileRepository>(scope.ServiceProvider.GetRequiredService<IEligibilityProfileRepository>());
        Assert.IsType<TournamentRegistrationRepository>(scope.ServiceProvider.GetRequiredService<ITournamentRegistrationRepository>());
        Assert.IsType<RegistrationReadRepository>(scope.ServiceProvider.GetRequiredService<IRegistrationReadRepository>());
        Assert.Same(
            scope.ServiceProvider.GetRequiredService<IPlayerRepository>(),
            scope.ServiceProvider.GetRequiredService<IPlayerRepository>());
        Assert.NotSame(
            scope.ServiceProvider.GetRequiredService<IPlayerRepository>(),
            otherScope.ServiceProvider.GetRequiredService<IPlayerRepository>());
    }
}
