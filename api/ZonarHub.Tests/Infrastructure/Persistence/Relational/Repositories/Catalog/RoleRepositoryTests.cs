using Microsoft.EntityFrameworkCore;
using ZonarHub.Application.Abstractions;
using ZonarHub.Infrastructure.Persistence.Relational;
using ZonarHub.Infrastructure.Persistence.Relational.Repositories.Catalog;
using static ZonarHub.Tests.Infrastructure.Persistence.Relational.Repositories.Catalog.CatalogDatabase;

namespace ZonarHub.Tests.Infrastructure.Persistence.Relational.Repositories.Catalog;

[Collection(PostgreSqlCollection.Name)]
public sealed class RoleRepositoryTests(PostgreSqlFixture fixture)
{
    [Fact]
    public async Task List_ReturnsEveryRoleOrderedByName()
    {
        await using var context = await OpenAsync(fixture, GetType());

        var roles = await new RoleRepository(context).ListAsync();

        Assert.Equal(await context.Roles.CountAsync(), roles.Count);
        Assert.Equal(
            ["admin", "editor", "player", "system_admin", "user", "viewer"],
            roles.Where(r => r.Id.StartsWith("role00", StringComparison.Ordinal)).Select(r => r.Name));
        var admin = Assert.Single(roles, r => r.Id == "role002");
        Assert.Equal("admin", admin.Name);
        Assert.Equal("Tenant administration and operational management permissions", admin.Description);
        Assert.True(admin.IsActive);
        Assert.True(admin.IsSystem);
    }

    [Fact]
    public async Task GetById_TrimsTheId_AndReturnsNullWhenMissing()
    {
        await using var context = await OpenAsync(fixture, GetType());
        var repository = new RoleRepository(context);

        Assert.Equal("viewer", (await repository.GetByIdAsync("  role003 "))?.Name);
        Assert.Null(await repository.GetByIdAsync("missing-" + Token()));
    }

    [Fact]
    public async Task GetByName_TrimsAndLowercasesTheName_AndReturnsNullWhenMissing()
    {
        await using var context = await OpenAsync(fixture, GetType());
        var repository = new RoleRepository(context);

        Assert.Equal("role004", (await repository.GetByNameAsync(" EDITOR  "))?.Id);
        Assert.Null(await repository.GetByNameAsync("missing-" + Token()));
    }

    [Fact]
    public async Task Add_IsStoredBySaveChanges()
    {
        await using var context = await OpenAsync(fixture, GetType());
        var role = NewRole();

        await new RoleRepository(context).AddAsync(role);

        Assert.Null(await ReadAsync(role.Id));
        await new EfUnitOfWork(context).SaveChangesAsync();
        Assert.Equal(role, await ReadAsync(role.Id));
    }

    [Fact]
    public async Task Add_WithATakenName_IsRefusedByUxRolesName()
    {
        await using var context = await OpenAsync(fixture, GetType());
        var role = NewRole() with { Name = "admin" };

        await new RoleRepository(context).AddAsync(role);
        var refused = await Assert.ThrowsAsync<DbUpdateException>(() => new EfUnitOfWork(context).SaveChangesAsync());

        AssertUniqueViolation(refused, "ux_roles_name");
        Assert.Null(await ReadAsync(role.Id));
    }

    [Fact]
    public async Task Update_StoresNameDescriptionActiveAndUpdateTime_ButNotTheSystemFlagOrCreationTime()
    {
        var role = NewRole();
        await SeedAsync(role);
        await using var context = await OpenAsync(fixture, GetType());
        var changed = new RoleDefinition($" {role.Id} ", "renamed-" + Token(), "Changed", false, true, Now, Now);

        new RoleRepository(context).Update(changed);
        await new EfUnitOfWork(context).SaveChangesAsync();

        Assert.Equal(
            role with { Name = changed.Name, Description = "Changed", IsActive = false, UpdatedAtUtc = Now },
            await ReadAsync(role.Id));
    }

    [Fact]
    public async Task Remove_TrimsTheId_AndDeletesTheRoleOnSaveChanges()
    {
        var role = NewRole();
        await SeedAsync(role);
        await using var context = await OpenAsync(fixture, GetType());

        await new RoleRepository(context).RemoveAsync($"  {role.Id} ");
        await new EfUnitOfWork(context).SaveChangesAsync();

        Assert.Null(await ReadAsync(role.Id));
    }

    private static RoleDefinition NewRole()
    {
        var token = Token();
        return new RoleDefinition("role-" + token, "custom-" + token, "Custom role", true, false, Created, Updated);
    }

    private async Task SeedAsync(RoleDefinition role)
    {
        await using var context = await OpenAsync(fixture, GetType());
        await new RoleRepository(context).AddAsync(role);
        await new EfUnitOfWork(context).SaveChangesAsync();
    }

    private async Task<RoleDefinition?> ReadAsync(string id)
    {
        await using var context = await OpenAsync(fixture, GetType());
        return await new RoleRepository(context).GetByIdAsync(id);
    }
}
