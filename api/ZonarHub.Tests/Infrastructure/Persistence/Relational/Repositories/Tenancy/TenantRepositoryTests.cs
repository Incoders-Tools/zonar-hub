using Microsoft.EntityFrameworkCore;
using ZonarHub.Application.Abstractions;
using ZonarHub.Domain.Tenants;

namespace ZonarHub.Tests.Infrastructure.Persistence.Relational.Repositories.Tenancy;

[Collection(PostgreSqlCollection.Name)]
public sealed class TenantRepositoryTests(PostgreSqlFixture fixture) : IAsyncLifetime
{
    private TenancyTestHost _host = null!;

    public async Task InitializeAsync() => _host = await TenancyTestHost.CreateAsync(fixture, GetType());

    public async Task DisposeAsync() => await _host.DisposeAsync();

    [Fact]
    public async Task Add_IsStoredOnlyBySaveChanges_AndReadsBackEveryColumn()
    {
        var tenant = TenancyData.NewTenant(TenantPlanType.SingleUse);
        using var scope = _host.NewScope();
        var repository = scope.Get<ITenantRepository>();

        await repository.AddAsync(tenant);
        Assert.Null(await repository.GetByIdAsync(tenant.Id));
        await scope.SaveAsync();

        var stored = await repository.GetByIdAsync(tenant.Id);
        Assert.NotNull(stored);
        Assert.Equal(tenant.Name, stored.Name);
        Assert.Equal(tenant.Key, stored.Key);
        Assert.Equal(tenant.ContactEmail, stored.ContactEmail);
        Assert.Equal(TenantPlanType.SingleUse, stored.PlanType);
        Assert.True(stored.IsActive);
        Assert.Equal(TenancyTestHost.Now, stored.CreatedAtUtc);
        Assert.Equal(TenancyTestHost.Now, stored.UpdatedAtUtc);
        Assert.Equal("single_use", await _host.QueryAsync(c => c.Tenants.Where(t => t.Id == tenant.Id.Value).Select(t => t.PlanType).SingleAsync()));
    }

    [Fact]
    public async Task GetById_UnknownTenant_ReturnsNull()
    {
        using var scope = _host.NewScope();

        Assert.Null(await scope.Get<ITenantRepository>().GetByIdAsync(TenantId.New()));
    }

    [Fact]
    public async Task GetByContactEmail_MatchesTheTrimmedLowercaseEmail()
    {
        var row = TenancyData.TenantRow();
        await _host.InsertAsync(row);
        using var scope = _host.NewScope();
        var repository = scope.Get<ITenantRepository>();

        var found = await repository.GetByContactEmailAsync($"  {row.ContactEmail.ToUpperInvariant()} ");

        Assert.Equal(row.Id, found!.Id.Value);
        Assert.Null(await repository.GetByContactEmailAsync("missing@tenancy.test"));
    }

    [Theory]
    [InlineData("starter", TenantPlanType.Starter)]
    [InlineData("pro", TenantPlanType.Pro)]
    [InlineData("enterprise", TenantPlanType.Enterprise)]
    [InlineData("single_use", TenantPlanType.SingleUse)]
    [InlineData("singleuse", TenantPlanType.SingleUse)]
    [InlineData("ENTERPRISE", TenantPlanType.Enterprise)]
    [InlineData("legacy", TenantPlanType.Starter)]
    public async Task GetById_MapsStoredPlanTypes(string stored, TenantPlanType expected)
    {
        var row = TenancyData.TenantRow();
        row.PlanType = stored;
        await _host.InsertAsync(row);
        using var scope = _host.NewScope();

        var tenant = await scope.Get<ITenantRepository>().GetByIdAsync(new TenantId(row.Id));

        Assert.Equal(expected, tenant!.PlanType);
    }

    [Theory]
    [InlineData(TenantPlanType.Starter, "starter")]
    [InlineData(TenantPlanType.Pro, "pro")]
    [InlineData(TenantPlanType.Enterprise, "enterprise")]
    [InlineData((TenantPlanType)99, "starter")]
    public async Task Add_StoresThePlanTypeName(TenantPlanType planType, string expected)
    {
        var tenant = Tenant.Reconstitute(
            TenantId.New(), "Tenant", "t-" + Guid.NewGuid().ToString("N"), $"{Guid.NewGuid():N}@tenancy.test",
            planType, true, TenancyTestHost.Now, TenancyTestHost.Now);
        using var scope = _host.NewScope();

        await scope.Get<ITenantRepository>().AddAsync(tenant);
        await scope.SaveAsync();

        Assert.Equal(expected, await _host.QueryAsync(c => c.Tenants.Where(t => t.Id == tenant.Id.Value).Select(t => t.PlanType).SingleAsync()));
    }

    [Fact]
    public async Task Update_WritesEveryColumnExceptCreatedAt()
    {
        var row = TenancyData.TenantRow();
        await _host.InsertAsync(row);
        var later = TenancyTestHost.Now.AddDays(1);
        var changed = Tenant.Reconstitute(
            new TenantId(row.Id), "Renamed", row.Key + "-2", "renamed@tenancy.test", TenantPlanType.Enterprise,
            false, later, later);
        using var scope = _host.NewScope();

        scope.Get<ITenantRepository>().Update(changed);
        await scope.SaveAsync();

        var stored = await _host.QueryAsync(c => c.Tenants.SingleAsync(t => t.Id == row.Id));
        Assert.Equal("Renamed", stored.Name);
        Assert.Equal(row.Key + "-2", stored.Key);
        Assert.Equal("renamed@tenancy.test", stored.ContactEmail);
        Assert.Equal("enterprise", stored.PlanType);
        Assert.False(stored.IsActive);
        Assert.Equal(later, stored.UpdatedAtUtc);
        Assert.Equal(TenancyTestHost.Now, stored.CreatedAtUtc);
    }

    [Fact]
    public async Task Update_AfterAddInTheSameUnitOfWork_StoresTheUpdatedTenant()
    {
        var tenant = TenancyData.NewTenant();
        var renamed = Tenant.Reconstitute(
            tenant.Id, "Renamed", tenant.Key, tenant.ContactEmail, tenant.PlanType, true, TenancyTestHost.Now, TenancyTestHost.Now);
        using var scope = _host.NewScope();
        var repository = scope.Get<ITenantRepository>();

        await repository.AddAsync(tenant);
        repository.Update(renamed);
        await scope.SaveAsync();

        Assert.Equal("Renamed", (await repository.GetByIdAsync(tenant.Id))!.Name);
    }

    [Fact]
    public async Task Update_AfterAnEarlierSaveInTheSameScope_StoresTheChange()
    {
        var tenant = TenancyData.NewTenant();
        using var scope = _host.NewScope();
        var repository = scope.Get<ITenantRepository>();
        await repository.AddAsync(tenant);
        await scope.SaveAsync();

        repository.Update(Tenant.Reconstitute(
            tenant.Id, "Second", tenant.Key, tenant.ContactEmail, tenant.PlanType, true, TenancyTestHost.Now.AddDays(-5), TenancyTestHost.Now));
        await scope.SaveAsync();

        var stored = await _host.QueryAsync(c => c.Tenants.SingleAsync(t => t.Id == tenant.Id.Value));
        Assert.Equal("Second", stored.Name);
        Assert.Equal(TenancyTestHost.Now, stored.CreatedAtUtc);
    }
}
