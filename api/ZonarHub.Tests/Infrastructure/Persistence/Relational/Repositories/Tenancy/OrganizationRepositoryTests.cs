using Microsoft.EntityFrameworkCore;
using ZonarHub.Application.Abstractions;
using ZonarHub.Domain.Organizations;
using ZonarHub.Domain.Plans;
using ZonarHub.Infrastructure.Persistence.Relational.Rows;
using static ZonarHub.Tests.Infrastructure.Persistence.Relational.Repositories.Tenancy.TenancyData;

namespace ZonarHub.Tests.Infrastructure.Persistence.Relational.Repositories.Tenancy;

[Collection(PostgreSqlCollection.Name)]
public sealed class OrganizationRepositoryTests(PostgreSqlFixture fixture) : IAsyncLifetime
{
    private TenancyTestHost _host = null!;

    public async Task InitializeAsync() => _host = await TenancyTestHost.CreateAsync(fixture, GetType());

    public async Task DisposeAsync() => await _host.DisposeAsync();

    [Fact]
    public async Task Add_IsStoredOnlyBySaveChanges_AndReadsBackEveryColumnAndThePublicProfile()
    {
        var profile = OrganizationPublicProfile.Create(
            true, "https://club.example", "https://instagram.com/club", "https://facebook.com/club",
            "https://tiktok.com/@club", "https://youtube.com/@club", "+5491122334455", "hola@club.example");
        var organization = Organization.Create(
            OrganizationId.New(), Guid.NewGuid(), "Club", "Club SA", "About", OrganizationType.Academia, "https://logo",
            Guid.NewGuid(), TenancyTestHost.Now, profile).Value;
        using var scope = _host.NewScope();
        var repository = scope.Get<IOrganizationRepository>();

        await repository.AddAsync(organization);
        Assert.Null(await repository.GetByIdAsync(organization.Id));
        await scope.SaveAsync();

        var stored = await repository.GetByIdAsync(organization.Id);
        Assert.NotNull(stored);
        Assert.Equal(organization.TenantId, stored.TenantId);
        Assert.Equal("Club", stored.DisplayName);
        Assert.Equal("Club SA", stored.LegalName);
        Assert.Equal("About", stored.Description);
        Assert.Equal(OrganizationType.Academia, stored.Type);
        Assert.Equal("https://logo", stored.LogoUrl);
        Assert.True(stored.IsActive);
        Assert.Equal(organization.CreatedByUserId, stored.CreatedByUserId);
        Assert.Equal(TenancyTestHost.Now, stored.CreatedAtUtc);
        Assert.Equal(TenancyTestHost.Now, stored.UpdatedAtUtc);
        Assert.Equal(profile, stored.PublicProfile);
        Assert.Equal("academia", await _host.QueryAsync(c => c.Organizations.Where(o => o.Id == organization.Id.Value).Select(o => o.Type).SingleAsync()));
        Assert.Equal(("initial", "Inicial", (int?)1), (stored.Plan.Key, stored.Plan.Name, stored.Plan.MaxTournamentsPerMonth));
        Assert.Equal(Plan.InitialId.Value, await _host.QueryAsync(c => c.Organizations.Where(o => o.Id == organization.Id.Value).Select(o => o.PlanId).SingleAsync()));
    }

    [Fact]
    public async Task RowInsertedWithoutAPlan_GetsTheInitialPlanFromTheColumnDefault()
    {
        var row = OrganizationRow(Guid.NewGuid());
        row.PlanId = Guid.Empty;
        await _host.InsertAsync(row);
        using var scope = _host.NewScope();

        var organization = await scope.Get<IOrganizationRepository>().GetByIdAsync(new OrganizationId(row.Id));

        Assert.Equal(Plan.InitialId, organization!.Plan.Id);
    }

    [Fact]
    public async Task EveryRead_ReturnsTheOrganizationsOwnPlan_AndAnUpdateKeepsIt()
    {
        var pro = new PlanRow { Id = Guid.NewGuid(), Key = "pro-" + Guid.NewGuid().ToString("N"), Name = "Pro", MaxTournamentsPerMonth = null };
        var tenant = Guid.NewGuid();
        var row = OrganizationRow(tenant, "Pro Club");
        row.PlanId = pro.Id;
        await _host.InsertAsync(pro);
        await _host.InsertAsync(row);
        using var scope = _host.NewScope();
        var repository = scope.Get<IOrganizationRepository>();

        var byId = await repository.GetByIdAsync(new OrganizationId(row.Id));
        var byName = await repository.GetByTenantAndDisplayNameAsync(tenant, "pro club");
        var listed = Assert.Single((await repository.ListAsync(new OrganizationQuery(tenant, null, null, null, 1, 10))).Items);

        Assert.All(new[] { byId!, byName!, listed }, o => Assert.Equal((pro.Key, "Pro", (int?)null), (o.Plan.Key, o.Plan.Name, o.Plan.MaxTournamentsPerMonth)));
        Assert.Equal(new PlanId(pro.Id), byId!.Plan.Id);

        byId.Update("Renamed", null, null, OrganizationType.Estandar, null, true, TenancyTestHost.Now.AddDays(1));
        repository.Update(byId);
        await scope.SaveAsync();
        Assert.Equal(pro.Id, await _host.QueryAsync(c => c.Organizations.Where(o => o.Id == row.Id).Select(o => o.PlanId).SingleAsync()));
    }

    [Fact]
    public async Task GetById_RowWithoutProfileColumns_MapsToAnEmptyProfile()
    {
        var row = OrganizationRow(Guid.NewGuid(), type: "CIRCUITO");
        await _host.InsertAsync(row);
        using var scope = _host.NewScope();

        var organization = await scope.Get<IOrganizationRepository>().GetByIdAsync(new OrganizationId(row.Id));

        Assert.Equal(OrganizationType.Circuito, organization!.Type);
        Assert.Equal(OrganizationPublicProfile.Empty, organization.PublicProfile);
    }

    [Fact]
    public async Task GetById_UnknownOrganization_ReturnsNull()
    {
        using var scope = _host.NewScope();

        Assert.Null(await scope.Get<IOrganizationRepository>().GetByIdAsync(OrganizationId.New()));
    }

    [Fact]
    public async Task GetByTenantAndDisplayName_MatchesTheWholeNameIgnoringCaseAndSurroundingSpaces()
    {
        var tenant = Guid.NewGuid();
        var row = OrganizationRow(tenant, "Padel Club");
        await _host.InsertAsync(row, OrganizationRow(Guid.NewGuid(), "Padel Club"));
        using var scope = _host.NewScope();
        var repository = scope.Get<IOrganizationRepository>();

        Assert.Equal(row.Id, (await repository.GetByTenantAndDisplayNameAsync(tenant, "  PADEL club "))!.Id.Value);
        Assert.Null(await repository.GetByTenantAndDisplayNameAsync(tenant, "Padel"));
        Assert.Null(await repository.GetByTenantAndDisplayNameAsync(tenant, "Padel%"));
        Assert.Null(await repository.GetByTenantAndDisplayNameAsync(tenant, "Padel_Club"));
        Assert.Null(await repository.GetByTenantAndDisplayNameAsync(Guid.NewGuid(), "Padel Club"));
    }

    [Fact]
    public async Task List_FiltersBeforeCountingAndPaging_InCreationOrder()
    {
        var tenant = Guid.NewGuid();
        var first = OrganizationRow(tenant, "North Padel", createdAtUtc: TenancyTestHost.Now.AddMinutes(1));
        var second = OrganizationRow(tenant, "South padel", createdAtUtc: TenancyTestHost.Now.AddMinutes(2));
        var third = OrganizationRow(tenant, "PADEL West", createdAtUtc: TenancyTestHost.Now.AddMinutes(3));
        var other = OrganizationRow(tenant, "Tennis", createdAtUtc: TenancyTestHost.Now);
        await _host.InsertAsync(third, first, other, second, OrganizationRow(Guid.NewGuid(), "Foreign padel"));
        using var scope = _host.NewScope();
        var repository = scope.Get<IOrganizationRepository>();

        var page1 = await repository.ListAsync(new OrganizationQuery(tenant, "padel", null, null, 1, 2));
        var page2 = await repository.ListAsync(new OrganizationQuery(tenant, "padel", null, null, 2, 2));
        var all = await repository.ListAsync(new OrganizationQuery(tenant, null, null, null, 0, 10));

        Assert.Equal(3, page1.TotalCount);
        Assert.Equal([first.Id, second.Id], page1.Items.Select(o => o.Id.Value));
        Assert.Equal(3, page2.TotalCount);
        Assert.Equal([third.Id], page2.Items.Select(o => o.Id.Value));
        Assert.Equal(4, all.TotalCount);
        Assert.Equal([other.Id, first.Id, second.Id, third.Id], all.Items.Select(o => o.Id.Value));
    }

    [Theory]
    [InlineData("*pa%del*", 1)]
    [InlineData(" Pa ", 1)]
    [InlineData("%", 2)]
    [InlineData("   ", 2)]
    [InlineData("_", 0)]
    public async Task List_SearchIsLiteralCaseInsensitiveContains_IgnoringWildcards(string search, int expected)
    {
        var tenant = Guid.NewGuid();
        await _host.InsertAsync(OrganizationRow(tenant, "Big Padel"), OrganizationRow(tenant, "Tennis"));
        using var scope = _host.NewScope();

        var (_, total) = await scope.Get<IOrganizationRepository>().ListAsync(new OrganizationQuery(tenant, search, null, null, 1, 10));

        Assert.Equal(expected, total);
    }

    [Fact]
    public async Task List_FiltersByTypeAndActiveState()
    {
        var tenant = Guid.NewGuid();
        var circuit = OrganizationRow(tenant, "A", type: "circuito");
        var inactiveCircuit = OrganizationRow(tenant, "B", type: "circuito", isActive: false);
        await _host.InsertAsync(circuit, inactiveCircuit, OrganizationRow(tenant, "C", type: "academia"));
        using var scope = _host.NewScope();
        var repository = scope.Get<IOrganizationRepository>();

        var circuits = await repository.ListAsync(new OrganizationQuery(tenant, null, " Circuito ", null, 1, 10));
        var activeCircuits = await repository.ListAsync(new OrganizationQuery(tenant, null, "circuito", true, 1, 10));
        var inactive = await repository.ListAsync(new OrganizationQuery(tenant, null, "  ", false, 1, 10));

        Assert.Equal(2, circuits.TotalCount);
        Assert.Equal([circuit.Id], activeCircuits.Items.Select(o => o.Id.Value));
        Assert.Equal([inactiveCircuit.Id], inactive.Items.Select(o => o.Id.Value));
    }

    [Fact]
    public async Task List_WithoutTenant_ListsEveryTenant()
    {
        var name = "Global " + Guid.NewGuid().ToString("N");
        await _host.InsertAsync(OrganizationRow(Guid.NewGuid(), name), OrganizationRow(Guid.NewGuid(), name));
        using var scope = _host.NewScope();

        var (items, total) = await scope.Get<IOrganizationRepository>().ListAsync(new OrganizationQuery(null, name, null, null, 1, 1));

        Assert.Equal(2, total);
        Assert.Single(items);
    }

    [Fact]
    public async Task Update_WritesEditableColumns_AndKeepsTenantCreatorAndCreatedAt()
    {
        var row = OrganizationRow(Guid.NewGuid(), "Old");
        await _host.InsertAsync(row);
        var later = TenancyTestHost.Now.AddDays(1);
        var profile = OrganizationPublicProfile.Create(true, "https://new", null, null, null, null, null, "c@club.example");
        var changed = Organization.Reconstitute(
            new OrganizationId(row.Id), Guid.NewGuid(), "New", "Legal", "Desc", OrganizationType.Marca, "https://logo",
            false, Guid.NewGuid(), later, later, profile);
        using var scope = _host.NewScope();

        scope.Get<IOrganizationRepository>().Update(changed);
        await scope.SaveAsync();

        var stored = await _host.QueryAsync(c => c.Organizations.SingleAsync(o => o.Id == row.Id));
        Assert.Equal("New", stored.DisplayName);
        Assert.Equal("Legal", stored.LegalName);
        Assert.Equal("Desc", stored.Description);
        Assert.Equal("marca", stored.Type);
        Assert.Equal("https://logo", stored.LogoUrl);
        Assert.False(stored.IsActive);
        Assert.Equal(later, stored.UpdatedAtUtc);
        Assert.True(stored.PublicProfileEnabled);
        Assert.Equal("https://new", stored.WebsiteUrl);
        Assert.Equal("c@club.example", stored.ContactEmail);
        Assert.Equal(row.TenantId, stored.TenantId);
        Assert.Equal(row.CreatedByUserId, stored.CreatedByUserId);
        Assert.Equal(row.CreatedAtUtc, stored.CreatedAtUtc);
    }

    [Fact]
    public async Task Remove_DeletesOnSave()
    {
        var organization = NewOrganization(Guid.NewGuid());
        using (var setup = _host.NewScope())
        {
            await setup.Get<IOrganizationRepository>().AddAsync(organization);
            await setup.SaveAsync();
        }

        using var scope = _host.NewScope();
        scope.Get<IOrganizationRepository>().Remove(organization);
        Assert.True(await OrganizationExistsAsync(organization.Id));
        await scope.SaveAsync();

        Assert.False(await OrganizationExistsAsync(organization.Id));
    }

    [Fact]
    public async Task Remove_AfterAddInTheSameUnitOfWork_StoresNothing()
    {
        var organization = NewOrganization(Guid.NewGuid());
        using var scope = _host.NewScope();
        var repository = scope.Get<IOrganizationRepository>();

        await repository.AddAsync(organization);
        repository.Remove(organization);
        await scope.SaveAsync();

        Assert.False(await OrganizationExistsAsync(organization.Id));
    }

    [Fact]
    public async Task Update_AfterRemoveInTheSameUnitOfWork_KeepsTheRemoval()
    {
        var row = OrganizationRow(Guid.NewGuid());
        await _host.InsertAsync(row);
        var organization = Organization.Reconstitute(
            new OrganizationId(row.Id), row.TenantId, "Renamed", null, null, OrganizationType.Estandar, null, true,
            row.CreatedByUserId, row.CreatedAtUtc, row.UpdatedAtUtc);
        using var scope = _host.NewScope();
        var repository = scope.Get<IOrganizationRepository>();

        repository.Remove(organization);
        repository.Remove(organization);
        repository.Update(organization);
        await scope.SaveAsync();

        Assert.False(await OrganizationExistsAsync(organization.Id));
    }

    [Fact]
    public async Task Remove_OfAnUnknownOrganization_FailsTheSave()
    {
        using var scope = _host.NewScope();

        scope.Get<IOrganizationRepository>().Remove(NewOrganization(Guid.NewGuid()));

        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(scope.SaveAsync);
    }

    private Task<bool> OrganizationExistsAsync(OrganizationId id) =>
        _host.QueryAsync(c => c.Organizations.AnyAsync(o => o.Id == id.Value));
}
