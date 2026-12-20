using Microsoft.EntityFrameworkCore;
using ZonarHub.Application.Abstractions;
using ZonarHub.Domain.Organizations;
using ZonarHub.Domain.Sports;
using static ZonarHub.Tests.Infrastructure.Persistence.Relational.Repositories.Tenancy.TenancyData;

namespace ZonarHub.Tests.Infrastructure.Persistence.Relational.Repositories.Tenancy;

[Collection(PostgreSqlCollection.Name)]
public sealed class OrganizationSportRepositoryTests(PostgreSqlFixture fixture) : IAsyncLifetime
{
    private TenancyTestHost _host = null!;

    public async Task InitializeAsync() => _host = await TenancyTestHost.CreateAsync(fixture, GetType());

    public async Task DisposeAsync() => await _host.DisposeAsync();

    [Fact]
    public async Task GetEnabledSportIds_UnknownOrganization_IsEmpty()
    {
        using var scope = _host.NewScope();

        Assert.Empty(await scope.Get<IOrganizationSportRepository>().GetEnabledSportIdsAsync(OrganizationId.New()));
    }

    [Fact]
    public async Task SetEnabledSports_StoresDistinctSportsOnlyOnSave()
    {
        var organization = await NewOrganizationAsync();
        using var scope = _host.NewScope();
        var repository = scope.Get<IOrganizationSportRepository>();

        await repository.SetEnabledSportsAsync(organization, [new(PadelSportId), new(TenisSportId), new(TenisSportId)]);
        Assert.Empty(await repository.GetEnabledSportIdsAsync(organization));
        await scope.SaveAsync();

        Assert.Equal(
            new[] { PadelSportId, TenisSportId }.Order(),
            (await repository.GetEnabledSportIdsAsync(organization)).Select(id => id.Value).Order());
        Assert.All(
            await _host.QueryAsync(c => c.OrganizationSports.Where(r => r.OrganizationId == organization.Value).ToListAsync()),
            row => Assert.Equal(TenancyTestHost.Now, row.CreatedAtUtc));
    }

    [Fact]
    public async Task SetEnabledSports_ReplacesTheStoredSet_AndLeavesOtherOrganizationsAlone()
    {
        var organization = await NewOrganizationAsync();
        var other = await NewOrganizationAsync();
        await SetAndSaveAsync(organization, PadelSportId, TenisSportId);
        await SetAndSaveAsync(other, PadelSportId);

        await SetAndSaveAsync(organization, TenisSportId, FutbolSportId);

        Assert.Equal(new[] { TenisSportId, FutbolSportId }.Order(), await StoredAsync(organization));
        Assert.Equal([PadelSportId], await StoredAsync(other));
    }

    [Fact]
    public async Task SetEnabledSports_Empty_RemovesEverySport()
    {
        var organization = await NewOrganizationAsync();
        await SetAndSaveAsync(organization, PadelSportId);

        await SetAndSaveAsync(organization);

        Assert.Empty(await StoredAsync(organization));
    }

    [Fact]
    public async Task SetEnabledSports_RepeatedInOneUnitOfWork_KeepsTheLastSet()
    {
        var organization = await NewOrganizationAsync();
        await SetAndSaveAsync(organization, PadelSportId);
        using var scope = _host.NewScope();
        var repository = scope.Get<IOrganizationSportRepository>();

        await repository.SetEnabledSportsAsync(organization, []);
        await repository.SetEnabledSportsAsync(organization, [new(TenisSportId)]);
        await repository.SetEnabledSportsAsync(organization, [new(PadelSportId)]);
        await scope.SaveAsync();

        Assert.Equal([PadelSportId], await StoredAsync(organization));
    }

    [Fact]
    public async Task SetEnabledSports_ForAnOrganizationAddedInTheSameUnitOfWork_StoresBoth()
    {
        var tenant = Guid.NewGuid();
        var organization = NewOrganization(tenant);
        using var scope = _host.NewScope();

        await scope.Get<IOrganizationSportRepository>().SetEnabledSportsAsync(organization.Id, [new(PadelSportId)]);
        await scope.Get<IOrganizationRepository>().AddAsync(organization);
        await scope.SaveAsync();

        Assert.Equal([PadelSportId], await StoredAsync(organization.Id));
    }

    private async Task<OrganizationId> NewOrganizationAsync()
    {
        var row = OrganizationRow(Guid.NewGuid());
        await _host.InsertAsync(row);
        return new OrganizationId(row.Id);
    }

    private async Task SetAndSaveAsync(OrganizationId organization, params Guid[] sportIds)
    {
        using var scope = _host.NewScope();
        await scope.Get<IOrganizationSportRepository>().SetEnabledSportsAsync(organization, sportIds.Select(id => new SportId(id)));
        await scope.SaveAsync();
    }

    private async Task<List<Guid>> StoredAsync(OrganizationId organization) =>
        (await _host.QueryAsync(c => c.OrganizationSports.Where(r => r.OrganizationId == organization.Value).Select(r => r.SportId).ToListAsync()))
            .Order()
            .ToList();
}
