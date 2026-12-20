using Microsoft.EntityFrameworkCore;
using ZonarHub.Application.Abstractions;
using ZonarHub.Domain.Sports;
using ZonarHub.Domain.Tenants;
using static ZonarHub.Tests.Infrastructure.Persistence.Relational.Repositories.Tenancy.TenancyData;

namespace ZonarHub.Tests.Infrastructure.Persistence.Relational.Repositories.Tenancy;

[Collection(PostgreSqlCollection.Name)]
public sealed class TenantSportRepositoryTests(PostgreSqlFixture fixture) : IAsyncLifetime
{
    private TenancyTestHost _host = null!;

    public async Task InitializeAsync() => _host = await TenancyTestHost.CreateAsync(fixture, GetType());

    public async Task DisposeAsync() => await _host.DisposeAsync();

    [Fact]
    public async Task GetEnabledSportIds_UnknownTenant_IsEmpty()
    {
        using var scope = _host.NewScope();

        Assert.Empty(await scope.Get<ITenantSportRepository>().GetEnabledSportIdsAsync(TenantId.New()));
    }

    [Fact]
    public async Task SetEnabledSports_StoresDistinctSportsOnlyOnSave()
    {
        var tenant = TenantId.New();
        using var scope = _host.NewScope();
        var repository = scope.Get<ITenantSportRepository>();

        await repository.SetEnabledSportsAsync(tenant, [new(PadelSportId), new(TenisSportId), new(PadelSportId)]);
        Assert.Empty(await repository.GetEnabledSportIdsAsync(tenant));
        await scope.SaveAsync();

        Assert.Equal(
            new[] { PadelSportId, TenisSportId }.Order(),
            (await repository.GetEnabledSportIdsAsync(tenant)).Select(id => id.Value).Order());
        Assert.All(
            await _host.QueryAsync(c => c.TenantSports.Where(r => r.TenantId == tenant.Value).ToListAsync()),
            row => Assert.Equal(TenancyTestHost.Now, row.CreatedAtUtc));
    }

    [Fact]
    public async Task SetEnabledSports_ReplacesTheStoredSet_AndLeavesOtherTenantsAlone()
    {
        var tenant = TenantId.New();
        var other = TenantId.New();
        await SetAndSaveAsync(tenant, PadelSportId, TenisSportId);
        await SetAndSaveAsync(other, PadelSportId);

        await SetAndSaveAsync(tenant, TenisSportId, FutbolSportId);

        Assert.Equal(new[] { TenisSportId, FutbolSportId }.Order(), await StoredAsync(tenant));
        Assert.Equal([PadelSportId], await StoredAsync(other));
    }

    [Fact]
    public async Task SetEnabledSports_Empty_RemovesEverySport()
    {
        var tenant = TenantId.New();
        await SetAndSaveAsync(tenant, PadelSportId);

        await SetAndSaveAsync(tenant);

        Assert.Empty(await StoredAsync(tenant));
    }

    [Fact]
    public async Task SetEnabledSports_TwiceInOneUnitOfWork_KeepsTheLastSet()
    {
        var tenant = TenantId.New();
        await SetAndSaveAsync(tenant, PadelSportId);
        using var scope = _host.NewScope();
        var repository = scope.Get<ITenantSportRepository>();

        await repository.SetEnabledSportsAsync(tenant, [new(TenisSportId)]);
        await repository.SetEnabledSportsAsync(tenant, [new(PadelSportId), new(FutbolSportId)]);
        await scope.SaveAsync();

        Assert.Equal(new[] { PadelSportId, FutbolSportId }.Order(), await StoredAsync(tenant));
    }

    [Fact]
    public async Task SetEnabledSports_ClearedThenRestoredInOneUnitOfWork_KeepsTheRestoredSport()
    {
        var tenant = TenantId.New();
        await SetAndSaveAsync(tenant, PadelSportId);
        using var scope = _host.NewScope();
        var repository = scope.Get<ITenantSportRepository>();

        await repository.SetEnabledSportsAsync(tenant, []);
        await repository.SetEnabledSportsAsync(tenant, [new(PadelSportId)]);
        await scope.SaveAsync();

        Assert.Equal([PadelSportId], await StoredAsync(tenant));
    }

    private async Task SetAndSaveAsync(TenantId tenant, params Guid[] sportIds)
    {
        using var scope = _host.NewScope();
        await scope.Get<ITenantSportRepository>().SetEnabledSportsAsync(tenant, sportIds.Select(id => new SportId(id)));
        await scope.SaveAsync();
    }

    private async Task<List<Guid>> StoredAsync(TenantId tenant) =>
        (await _host.QueryAsync(c => c.TenantSports.Where(r => r.TenantId == tenant.Value).Select(r => r.SportId).ToListAsync()))
            .Order()
            .ToList();
}
