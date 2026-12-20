using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ZonarHub.Application.Abstractions;
using ZonarHub.Infrastructure.Persistence;
using ZonarHub.Infrastructure.Persistence.Relational.Repositories.Tenancy;
using ZonarHub.Tests.Common;

namespace ZonarHub.Tests.Infrastructure.Persistence.Relational.Repositories.Tenancy;

public sealed class TenancyRegistrationTests
{
    [Fact]
    public void PostgreSql_ResolvesEveryTenancyPortToItsEfCoreRepository()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Persistence:Provider"] = "PostgreSql",
                ["ConnectionStrings:ZonarHub"] = "Host=db.example.test;Database=zonarhub;Username=app",
            })
            .Build();
        using var services = new ServiceCollection()
            .AddLogging()
            .AddSingleton<IClock>(new TestClock(TenancyTestHost.Now))
            .AddPersistence(configuration)
            .BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
        using var scope = services.CreateScope();
        var provider = scope.ServiceProvider;

        Assert.IsType<TenantRepository>(provider.GetRequiredService<ITenantRepository>());
        Assert.IsType<TenantSportRepository>(provider.GetRequiredService<ITenantSportRepository>());
        Assert.IsType<OrganizationRepository>(provider.GetRequiredService<IOrganizationRepository>());
        Assert.IsType<OrganizationSportRepository>(provider.GetRequiredService<IOrganizationSportRepository>());
        Assert.IsType<UserRepository>(provider.GetRequiredService<IUserRepository>());
        Assert.IsType<UserOrganizationAssignmentRepository>(provider.GetRequiredService<IUserOrganizationAssignmentRepository>());
        Assert.IsType<UserOrganizationPermissionRepository>(provider.GetRequiredService<IUserOrganizationPermissionRepository>());
        Assert.IsType<ImpersonationSessionStore>(provider.GetRequiredService<IImpersonationSessionStore>());
    }
}
