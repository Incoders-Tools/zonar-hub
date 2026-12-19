using Microsoft.EntityFrameworkCore;
using ZonarHub.Application.Abstractions;
using static ZonarHub.Tests.Infrastructure.Persistence.Relational.Repositories.Tenancy.TenancyData;

namespace ZonarHub.Tests.Infrastructure.Persistence.Relational.Repositories.Tenancy;

[Collection(PostgreSqlCollection.Name)]
public sealed class UserOrganizationAssignmentRepositoryTests(PostgreSqlFixture fixture) : IAsyncLifetime
{
    private TenancyTestHost _host = null!;
    private Guid _orgA;
    private Guid _orgB;
    private Guid _orgC;

    public async Task InitializeAsync()
    {
        _host = await TenancyTestHost.CreateAsync(fixture, GetType());
        var tenant = Guid.NewGuid();
        var rows = new[] { OrganizationRow(tenant, "A"), OrganizationRow(tenant, "B"), OrganizationRow(tenant, "C") };
        await _host.InsertAsync(rows);
        (_orgA, _orgB, _orgC) = (rows[0].Id, rows[1].Id, rows[2].Id);
    }

    public async Task DisposeAsync() => await _host.DisposeAsync();

    [Fact]
    public async Task SetOrganizationIds_StoresDistinctIdsInListOrder_OnlyOnSave()
    {
        var user = await NewUserAsync();
        using var scope = _host.NewScope();
        var repository = scope.Get<IUserOrganizationAssignmentRepository>();

        await repository.SetOrganizationIdsAsync(user, [_orgC, _orgA, _orgC, _orgB]);
        Assert.Empty(await repository.GetOrganizationIdsByUserIdAsync(user));
        await scope.SaveAsync();

        Assert.Equal([_orgC, _orgA, _orgB], await repository.GetOrganizationIdsByUserIdAsync(user));
        var rows = await _host.QueryAsync(c => c.UserOrganizationAssignments.Where(a => a.UserId == user).OrderBy(a => a.SortOrder).ToListAsync());
        Assert.Equal([0, 1, 2], rows.Select(r => r.SortOrder));
        Assert.All(rows, row => Assert.Equal(TenancyTestHost.Now, row.CreatedAtUtc));
    }

    [Fact]
    public async Task SetOrganizationIds_ReplacesAndReordersTheStoredAssignments()
    {
        var user = await NewUserAsync();
        var other = await NewUserAsync();
        await SetAndSaveAsync(user, _orgA, _orgB);
        await SetAndSaveAsync(other, _orgA);

        await SetAndSaveAsync(user, _orgC, _orgA);

        Assert.Equal([_orgC, _orgA], await GetAsync(user));
        Assert.Equal([_orgA], await GetAsync(other));
    }

    [Fact]
    public async Task SetOrganizationIds_Empty_RemovesEveryAssignment()
    {
        var user = await NewUserAsync();
        await SetAndSaveAsync(user, _orgA);

        await SetAndSaveAsync(user);

        Assert.Empty(await GetAsync(user));
    }

    [Fact]
    public async Task SetOrganizationIds_RepeatedInOneUnitOfWork_KeepsTheLastList()
    {
        var user = await NewUserAsync();
        await SetAndSaveAsync(user, _orgA, _orgB);
        using var scope = _host.NewScope();
        var repository = scope.Get<IUserOrganizationAssignmentRepository>();

        await repository.RemoveByUserIdAsync(user);
        await repository.SetOrganizationIdsAsync(user, [_orgC]);
        await repository.SetOrganizationIdsAsync(user, [_orgB, _orgA]);
        await scope.SaveAsync();

        Assert.Equal([_orgB, _orgA], await GetAsync(user));
    }

    [Fact]
    public async Task SetOrganizationIds_ForAUserAddedInTheSameUnitOfWork_StoresBoth()
    {
        var user = NewUser();
        using var scope = _host.NewScope();

        await scope.Get<IUserRepository>().AddAsync(user);
        await scope.Get<IUserOrganizationAssignmentRepository>().SetOrganizationIdsAsync(user.Id.Value, [_orgA]);
        await scope.SaveAsync();

        Assert.Equal([_orgA], await GetAsync(user.Id.Value));
    }

    [Fact]
    public async Task RemoveByUserId_DeletesOnlyThatUsersAssignmentsOnSave()
    {
        var user = await NewUserAsync();
        var other = await NewUserAsync();
        await SetAndSaveAsync(user, _orgA, _orgB);
        await SetAndSaveAsync(other, _orgA);
        using var scope = _host.NewScope();

        await scope.Get<IUserOrganizationAssignmentRepository>().RemoveByUserIdAsync(user);
        Assert.Equal(2, (await GetAsync(user)).Count);
        await scope.SaveAsync();

        Assert.Empty(await GetAsync(user));
        Assert.Equal([_orgA], await GetAsync(other));
    }

    [Fact]
    public async Task GetOrganizationIdsByUserIds_ReturnsEveryRequestedUser_InSortOrder()
    {
        var user = await NewUserAsync();
        var other = await NewUserAsync();
        var unassigned = Guid.NewGuid();
        await SetAndSaveAsync(user, _orgB, _orgA);
        await SetAndSaveAsync(other, _orgC);
        using var scope = _host.NewScope();

        var result = await scope.Get<IUserOrganizationAssignmentRepository>().GetOrganizationIdsByUserIdsAsync([user, other, unassigned]);

        Assert.Equal(3, result.Count);
        Assert.Equal([_orgB, _orgA], result[user]);
        Assert.Equal([_orgC], result[other]);
        Assert.Empty(result[unassigned]);
    }

    [Fact]
    public async Task GetOrganizationIdsByUserIds_NoUsers_IsEmpty()
    {
        using var scope = _host.NewScope();

        Assert.Empty(await scope.Get<IUserOrganizationAssignmentRepository>().GetOrganizationIdsByUserIdsAsync([]));
    }

    private async Task<Guid> NewUserAsync()
    {
        var row = UserRow($"{Guid.NewGuid():N}@tenancy.test");
        await _host.InsertAsync(row);
        return row.Id;
    }

    private async Task SetAndSaveAsync(Guid user, params Guid[] organizationIds)
    {
        using var scope = _host.NewScope();
        await scope.Get<IUserOrganizationAssignmentRepository>().SetOrganizationIdsAsync(user, organizationIds);
        await scope.SaveAsync();
    }

    private async Task<IReadOnlyList<Guid>> GetAsync(Guid user)
    {
        using var scope = _host.NewScope();
        return await scope.Get<IUserOrganizationAssignmentRepository>().GetOrganizationIdsByUserIdAsync(user);
    }
}
