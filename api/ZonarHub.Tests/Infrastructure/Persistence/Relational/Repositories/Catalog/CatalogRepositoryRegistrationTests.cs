using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ZonarHub.Application.Abstractions;
using ZonarHub.Infrastructure.Persistence;
using ZonarHub.Infrastructure.Persistence.Relational.Repositories.Catalog;
using ZonarHub.Tests.Common;

namespace ZonarHub.Tests.Infrastructure.Persistence.Relational.Repositories.Catalog;

public sealed class CatalogRepositoryRegistrationTests
{
    public static TheoryData<Type, Type> Ports => new()
    {
        { typeof(ISportRepository), typeof(SportRepository) },
        { typeof(IGenderRepository), typeof(GenderRepository) },
        { typeof(ICategoryRepository), typeof(CategoryRepository) },
        { typeof(IRoleRepository), typeof(RoleRepository) },
        { typeof(ITournamentModalityRepository), typeof(TournamentModalityRepository) },
        { typeof(ITournamentStatusRepository), typeof(TournamentStatusRepository) },
        { typeof(ITournamentRuleRepository), typeof(TournamentRuleRepository) },
        { typeof(IEmailTemplateRepository), typeof(EmailTemplateRepository) },
        { typeof(ISystemSettingRepository), typeof(SystemSettingRepository) },
        { typeof(ISystemPermissionCatalogRepository), typeof(SystemPermissionCatalogRepository) },
    };

    [Theory]
    [MemberData(nameof(Ports))]
    public void PostgreSql_ResolvesTheEfCoreRepository_OncePerScope(Type port, Type implementation)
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
        using var first = services.CreateScope();
        using var second = services.CreateScope();

        var resolved = first.ServiceProvider.GetRequiredService(port);

        Assert.IsType(implementation, resolved);
        Assert.Same(resolved, first.ServiceProvider.GetRequiredService(port));
        Assert.NotSame(resolved, second.ServiceProvider.GetRequiredService(port));
    }
}
