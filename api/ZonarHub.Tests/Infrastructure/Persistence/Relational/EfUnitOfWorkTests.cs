using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ZonarHub.Application.Abstractions;
using ZonarHub.Infrastructure.Persistence;
using ZonarHub.Infrastructure.Persistence.Relational;

namespace ZonarHub.Tests.Infrastructure.Persistence.Relational;

[Collection(PostgreSqlCollection.Name)]
public sealed class EfUnitOfWorkTests(PostgreSqlFixture fixture)
{
    [Fact]
    public async Task SaveChanges_StoresEveryTrackedChange()
    {
        await using var provider = await BuildProviderAsync();
        using var scope = provider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ZonarHubDbContext>();
        var first = TestRows.Tenant("uow-first");
        var second = TestRows.Tenant("uow-second");
        context.Tenants.AddRange(first, second);

        var written = await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync();

        Assert.Equal(2, written);
        Assert.Equal(2, await CountTenantsAsync(provider, first.Id, second.Id));
    }

    [Fact]
    public async Task SaveChanges_WhenOneChangeFails_StoresNone()
    {
        await using var provider = await BuildProviderAsync();
        using var scope = provider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ZonarHubDbContext>();
        var tenant = TestRows.Tenant("uow-rolled-back");
        context.Tenants.Add(tenant);
        context.Courts.Add(TestRows.Court(complexId: Guid.NewGuid()));

        await Assert.ThrowsAsync<DbUpdateException>(
            () => scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync());

        Assert.Equal(0, await CountTenantsAsync(provider, tenant.Id));
    }

    private async Task<ServiceProvider> BuildProviderAsync()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Persistence:Provider"] = "PostgreSql",
                ["ConnectionStrings:ZonarHub"] = await fixture.DatabaseForAsync(GetType()),
            })
            .Build();

        return new ServiceCollection().AddPersistence(configuration).BuildServiceProvider();
    }

    private static async Task<int> CountTenantsAsync(ServiceProvider provider, params Guid[] ids)
    {
        using var scope = provider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ZonarHubDbContext>();

        return await context.Tenants.CountAsync(t => ids.Contains(t.Id));
    }
}
