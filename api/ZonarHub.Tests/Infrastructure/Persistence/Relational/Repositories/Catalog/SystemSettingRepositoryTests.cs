using Microsoft.EntityFrameworkCore;
using ZonarHub.Application.Abstractions;
using ZonarHub.Domain.SystemSettings;
using ZonarHub.Infrastructure.Persistence.Relational;
using ZonarHub.Infrastructure.Persistence.Relational.Repositories.Catalog;
using ZonarHub.Infrastructure.Persistence.Relational.Rows;
using static ZonarHub.Tests.Infrastructure.Persistence.Relational.Repositories.Catalog.CatalogDatabase;

namespace ZonarHub.Tests.Infrastructure.Persistence.Relational.Repositories.Catalog;

[Collection(PostgreSqlCollection.Name)]
public sealed class SystemSettingRepositoryTests(PostgreSqlFixture fixture)
{
    [Fact]
    public async Task Add_StoresTheSettingWithItsOwnerScopeKey()
    {
        var (tenantId, userId) = await SeedOwnersAsync();
        var key = "UI.Theme." + Token();
        var global = NewSetting(key, SystemSettingScope.Global);
        var tenant = NewSetting(key, SystemSettingScope.Tenant, tenantId);
        var user = NewSetting(key, SystemSettingScope.User, tenantId, userId);

        await SeedAsync(global, tenant, user);

        var lower = key.ToLowerInvariant();
        Assert.Equal($"{lower}|global||", (await ReadRowAsync(global.Id))?.OwnerScopeKey);
        Assert.Equal($"{lower}|tenant|{tenantId}|", (await ReadRowAsync(tenant.Id))?.OwnerScopeKey);
        Assert.Equal($"{lower}|user|{tenantId}|{userId}", (await ReadRowAsync(user.Id))?.OwnerScopeKey);
        var stored = await ReadAsync(user.Id);
        Assert.NotNull(stored);
        Assert.Equal(key, stored.Key);
        Assert.Equal("dark", stored.Value);
        Assert.Equal(SystemSettingScope.User, stored.Scope);
        Assert.Equal(tenantId, stored.TenantId);
        Assert.Equal(userId, stored.UserId);
        Assert.Equal(Created, stored.CreatedAtUtc);
        Assert.Equal(Updated, stored.UpdatedAtUtc);
        Assert.Equal(SystemSettingScope.Tenant, (await ReadAsync(tenant.Id))?.Scope);
        Assert.Equal(SystemSettingScope.Global, (await ReadAsync(global.Id))?.Scope);
    }

    [Fact]
    public async Task Add_OfTheSameKeyInAnotherCase_ForTheSameOwner_IsRefusedByTheOwnerScopeIndex()
    {
        var key = "dup." + Token();
        await SeedAsync(NewSetting(key, SystemSettingScope.Global));
        await using var context = await OpenAsync(fixture, GetType());
        var duplicate = NewSetting(key.ToUpperInvariant(), SystemSettingScope.Global);

        await new SystemSettingRepository(context).AddAsync(duplicate);
        var refused = await Assert.ThrowsAsync<DbUpdateException>(() => new EfUnitOfWork(context).SaveChangesAsync());

        AssertUniqueViolation(refused, "ux_system_settings_scope_key_owner");
        Assert.Null(await ReadAsync(duplicate.Id));
    }

    [Fact]
    public async Task GetById_WhenMissing_ReturnsNull()
    {
        await using var context = await OpenAsync(fixture, GetType());

        Assert.Null(await new SystemSettingRepository(context).GetByIdAsync(SystemSettingId.New()));
    }

    [Fact]
    public async Task GetByKey_MatchesTheKeyIgnoringCaseAndSpaces_OnlyForTheSameScopeAndOwner()
    {
        var (tenantId, userId) = await SeedOwnersAsync();
        var key = "Locale." + Token();
        var userSetting = NewSetting(key, SystemSettingScope.User, tenantId, userId);
        await SeedAsync(userSetting);
        await using var context = await OpenAsync(fixture, GetType());
        var repository = new SystemSettingRepository(context);

        var found = await repository.GetByKeyAsync($"  {key.ToUpperInvariant()} ", SystemSettingScope.User, tenantId, userId);

        Assert.Equal(userSetting.Id, found?.Id);
        Assert.Null(await repository.GetByKeyAsync(key, SystemSettingScope.Global, null, null));
        Assert.Null(await repository.GetByKeyAsync(key, SystemSettingScope.User, tenantId, null));
        Assert.Null(await repository.GetByKeyAsync(key, SystemSettingScope.User, null, userId));
        Assert.Null(await repository.GetByKeyAsync(key, SystemSettingScope.Tenant, tenantId, null));
    }

    [Fact]
    public async Task List_FiltersByScopeOwnerAndKey_OrdersByKeyThenCreation_AndPages()
    {
        var (tenantId, userId) = await SeedOwnersAsync();
        var tag = Token();
        var later = Created.AddMinutes(5);
        var b = NewSetting($"b.{tag}", SystemSettingScope.User, tenantId, userId);
        var aLater = NewSetting($"a.{tag}", SystemSettingScope.User, tenantId, userId, later);
        var aTenant = NewSetting($"a.{tag}", SystemSettingScope.Tenant, tenantId);
        var cGlobal = NewSetting($"c.{tag}", SystemSettingScope.Global);
        await SeedAsync(b, aLater, aTenant, cGlobal);
        await using var context = await OpenAsync(fixture, GetType());
        var repository = new SystemSettingRepository(context);

        var byKey = await repository.ListAsync(new SystemSettingQuery(null, null, null, tag.ToUpperInvariant(), 1, int.MaxValue));
        var byUser = await repository.ListAsync(new SystemSettingQuery(SystemSettingScope.User, tenantId, userId, null, 1, int.MaxValue));
        var byTenant = await repository.ListAsync(new SystemSettingQuery(null, tenantId, null, $"*{tag}%", 2, 2));
        var global = await repository.ListAsync(new SystemSettingQuery(SystemSettingScope.Global, null, null, tag, 1, 10));

        Assert.Equal(4, byKey.TotalCount);
        Assert.Equal([aTenant.Id, aLater.Id, b.Id, cGlobal.Id], byKey.Items.Select(s => s.Id));
        Assert.Equal([aLater.Id, b.Id], byUser.Items.Select(s => s.Id));
        Assert.Equal(3, byTenant.TotalCount);
        Assert.Equal([b.Id], byTenant.Items.Select(s => s.Id));
        Assert.Equal([cGlobal.Id], global.Items.Select(s => s.Id));
    }

    [Fact]
    public async Task Update_StoresTheNewValues_AndRecomputesTheOwnerScopeKey()
    {
        var (tenantId, _) = await SeedOwnersAsync();
        var key = "Mode." + Token();
        var setting = NewSetting(key, SystemSettingScope.Global);
        await SeedAsync(setting);
        await using var context = await OpenAsync(fixture, GetType());
        var current = await new SystemSettingRepository(context).GetByIdAsync(setting.Id);
        Assert.True(current!.Update("light", SystemSettingScope.Tenant, tenantId, null, Now).IsSuccess);

        new SystemSettingRepository(context).Update(current);
        await new EfUnitOfWork(context).SaveChangesAsync();

        var row = await ReadRowAsync(setting.Id);
        Assert.NotNull(row);
        Assert.Equal("light", row.Value);
        Assert.Equal("tenant", row.Scope);
        Assert.Equal(tenantId, row.TenantId);
        Assert.Equal($"{key.ToLowerInvariant()}|tenant|{tenantId}|", row.OwnerScopeKey);
        Assert.Equal(Created, row.CreatedAtUtc);
        Assert.Equal(Now, row.UpdatedAtUtc);
    }

    [Fact]
    public async Task Remove_DeletesTheSettingOnSaveChanges()
    {
        var setting = NewSetting("gone." + Token(), SystemSettingScope.Global);
        await SeedAsync(setting);
        await using var context = await OpenAsync(fixture, GetType());

        new SystemSettingRepository(context).Remove(setting);
        await new EfUnitOfWork(context).SaveChangesAsync();

        Assert.Null(await ReadAsync(setting.Id));
    }

    private static SystemSetting NewSetting(
        string key,
        SystemSettingScope scope,
        Guid? tenantId = null,
        Guid? userId = null,
        DateTime? createdAtUtc = null) =>
        SystemSetting.Reconstitute(SystemSettingId.New(), key, "dark", scope, tenantId, userId, createdAtUtc ?? Created, Updated);

    private async Task<(Guid TenantId, Guid UserId)> SeedOwnersAsync()
    {
        await using var context = await OpenAsync(fixture, GetType());
        var tenant = TestRows.Tenant("t-" + Token());
        var user = new UserRow
        {
            Id = Guid.NewGuid(),
            Email = $"{Token()}@example.test",
            FullName = "Settings Owner",
            PasswordHash = "hash",
            Role = "user",
            RoleId = "role005",
            TenantId = tenant.Id,
            IsActive = true,
            CreatedAtUtc = Created,
            UpdatedAtUtc = Created,
        };
        context.AddRange(tenant, user);
        await context.SaveChangesAsync();

        return (tenant.Id, user.Id);
    }

    private async Task SeedAsync(params SystemSetting[] settings)
    {
        await using var context = await OpenAsync(fixture, GetType());
        var repository = new SystemSettingRepository(context);
        foreach (var setting in settings)
        {
            await repository.AddAsync(setting);
        }

        await new EfUnitOfWork(context).SaveChangesAsync();
    }

    private async Task<SystemSetting?> ReadAsync(SystemSettingId id)
    {
        await using var context = await OpenAsync(fixture, GetType());
        return await new SystemSettingRepository(context).GetByIdAsync(id);
    }

    private async Task<SystemSettingRow?> ReadRowAsync(SystemSettingId id)
    {
        await using var context = await OpenAsync(fixture, GetType());
        return await context.SystemSettings.AsNoTracking().SingleOrDefaultAsync(s => s.Id == id.Value);
    }
}
