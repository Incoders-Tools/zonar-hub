using Microsoft.EntityFrameworkCore;
using ZonarHub.Application.Abstractions;
using static ZonarHub.Tests.Infrastructure.Persistence.Relational.Repositories.Tenancy.TenancyData;

namespace ZonarHub.Tests.Infrastructure.Persistence.Relational.Repositories.Tenancy;

[Collection(PostgreSqlCollection.Name)]
public sealed class UserOrganizationPermissionRepositoryTests(PostgreSqlFixture fixture) : IAsyncLifetime
{
    private const string Dashboard = "dashboard";
    private const string Tournaments = "tournaments";

    private TenancyTestHost _host = null!;
    private Guid _orgLow;
    private Guid _orgHigh;

    public async Task InitializeAsync()
    {
        _host = await TenancyTestHost.CreateAsync(fixture, GetType());
        var low = OrganizationRow(Guid.NewGuid(), "Low", Guid.Parse("00000000-0000-0000-0000-00000000000a"));
        var high = OrganizationRow(Guid.NewGuid(), "High", Guid.Parse("ffffffff-0000-0000-0000-00000000000a"));
        if (!await _host.QueryAsync(c => c.Organizations.AnyAsync(o => o.Id == low.Id)))
        {
            await _host.InsertAsync(low, high);
        }

        (_orgLow, _orgHigh) = (low.Id, high.Id);
    }

    public async Task DisposeAsync() => await _host.DisposeAsync();

    [Fact]
    public async Task SetPermissions_NormalizesAndDeduplicates_AndStoresOnlyOnSave()
    {
        var user = await NewUserAsync();
        using var scope = _host.NewScope();
        var repository = scope.Get<IUserOrganizationPermissionRepository>();

        await repository.SetPermissionsAsync(user,
        [
            new(_orgHigh, " Tournaments "),
            new(_orgLow, "DASHBOARD"),
            new(_orgLow, "dashboard"),
            new(Guid.Empty, Dashboard),
            new(_orgLow, "   "),
        ]);
        Assert.Empty(await repository.GetByUserIdAsync(user));
        await scope.SaveAsync();

        Assert.Equal(
            [new(_orgLow, Dashboard), new(_orgHigh, Tournaments)],
            await repository.GetByUserIdAsync(user));
        Assert.All(
            await _host.QueryAsync(c => c.UserOrganizationPermissions.Where(p => p.UserId == user).ToListAsync()),
            row => Assert.Equal((TenancyTestHost.Now, TenancyTestHost.Now), (row.CreatedAtUtc, row.UpdatedAtUtc)));
    }

    [Fact]
    public async Task GetByUserId_OrdersByOrganization()
    {
        var user = await NewUserAsync();
        await SetAndSaveAsync(user, (_orgHigh, Dashboard), (_orgLow, Tournaments), (_orgLow, Dashboard));
        using var scope = _host.NewScope();

        var permissions = await scope.Get<IUserOrganizationPermissionRepository>().GetByUserIdAsync(user);

        Assert.Equal([new(_orgLow, Dashboard), new(_orgLow, Tournaments), new(_orgHigh, Dashboard)], permissions);
    }

    [Fact]
    public async Task GetToolKeys_ReturnsTheToolsOfOneOrganization()
    {
        var user = await NewUserAsync();
        await SetAndSaveAsync(user, (_orgLow, Dashboard), (_orgLow, Tournaments), (_orgHigh, Dashboard));
        using var scope = _host.NewScope();
        var repository = scope.Get<IUserOrganizationPermissionRepository>();

        Assert.Equal([Dashboard, Tournaments], (await repository.GetToolKeysAsync(user, _orgLow)).Order());
        Assert.Equal([Dashboard], await repository.GetToolKeysAsync(user, _orgHigh));
        Assert.Empty(await repository.GetToolKeysAsync(user, Guid.NewGuid()));
    }

    [Fact]
    public async Task SetPermissions_ReplacesTheStoredSet_AndLeavesOtherUsersAlone()
    {
        var user = await NewUserAsync();
        var other = await NewUserAsync();
        await SetAndSaveAsync(user, (_orgLow, Dashboard), (_orgLow, Tournaments));
        await SetAndSaveAsync(other, (_orgLow, Dashboard));

        await SetAndSaveAsync(user, (_orgLow, Tournaments), (_orgHigh, Dashboard));

        Assert.Equal([new(_orgLow, Tournaments), new(_orgHigh, Dashboard)], await GetAsync(user));
        Assert.Equal([new(_orgLow, Dashboard)], await GetAsync(other));
    }

    [Fact]
    public async Task SetPermissions_RepeatedInOneUnitOfWork_KeepsTheLastSet()
    {
        var user = await NewUserAsync();
        await SetAndSaveAsync(user, (_orgLow, Dashboard));
        using var scope = _host.NewScope();
        var repository = scope.Get<IUserOrganizationPermissionRepository>();

        await repository.RemoveByUserIdAsync(user);
        await repository.SetPermissionsAsync(user, [new(_orgHigh, Tournaments)]);
        await repository.SetPermissionsAsync(user, [new(_orgLow, Dashboard)]);
        await scope.SaveAsync();

        Assert.Equal([new(_orgLow, Dashboard)], await GetAsync(user));
    }

    [Fact]
    public async Task SetPermissions_UnknownTool_FailsTheSave()
    {
        var user = await NewUserAsync();
        using var scope = _host.NewScope();

        await scope.Get<IUserOrganizationPermissionRepository>().SetPermissionsAsync(user, [new(_orgLow, "no-such-tool")]);

        await Assert.ThrowsAsync<DbUpdateException>(scope.SaveAsync);
    }

    [Fact]
    public async Task RemoveByUserId_DeletesOnlyThatUsersPermissionsOnSave()
    {
        var user = await NewUserAsync();
        var other = await NewUserAsync();
        await SetAndSaveAsync(user, (_orgLow, Dashboard));
        await SetAndSaveAsync(other, (_orgLow, Dashboard));
        using var scope = _host.NewScope();

        await scope.Get<IUserOrganizationPermissionRepository>().RemoveByUserIdAsync(user);
        Assert.Single(await GetAsync(user));
        await scope.SaveAsync();

        Assert.Empty(await GetAsync(user));
        Assert.Single(await GetAsync(other));
    }

    private async Task<Guid> NewUserAsync()
    {
        var row = UserRow($"{Guid.NewGuid():N}@tenancy.test");
        await _host.InsertAsync(row);
        return row.Id;
    }

    private async Task SetAndSaveAsync(Guid user, params (Guid OrganizationId, string ToolKey)[] permissions)
    {
        using var scope = _host.NewScope();
        await scope.Get<IUserOrganizationPermissionRepository>().SetPermissionsAsync(
            user, permissions.Select(p => new UserOrganizationPermission(p.OrganizationId, p.ToolKey)).ToList());
        await scope.SaveAsync();
    }

    private async Task<IReadOnlyList<UserOrganizationPermission>> GetAsync(Guid user)
    {
        using var scope = _host.NewScope();
        return await scope.Get<IUserOrganizationPermissionRepository>().GetByUserIdAsync(user);
    }
}
