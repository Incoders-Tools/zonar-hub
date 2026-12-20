using Microsoft.EntityFrameworkCore;
using ZonarHub.Application.Abstractions;
using ZonarHub.Domain.Users;
using ZonarHub.Infrastructure.Persistence.Relational.Rows;
using static ZonarHub.Tests.Infrastructure.Persistence.Relational.Repositories.Tenancy.TenancyData;

namespace ZonarHub.Tests.Infrastructure.Persistence.Relational.Repositories.Tenancy;

[Collection(PostgreSqlCollection.Name)]
public sealed class UserRepositoryTests(PostgreSqlFixture fixture) : IAsyncLifetime
{
    private TenancyTestHost _host = null!;

    public async Task InitializeAsync() => _host = await TenancyTestHost.CreateAsync(fixture, GetType());

    public async Task DisposeAsync() => await _host.DisposeAsync();

    [Fact]
    public async Task Add_IsStoredOnlyBySaveChanges_AndReadsBackEveryColumn()
    {
        var tenant = TenantRow();
        var organization = OrganizationRow(tenant.Id);
        await _host.InsertAsync(tenant, organization);
        var expires = TenancyTestHost.Now.AddHours(1);
        var user = User.Reconstitute(
            UserId.New(), $"{Guid.NewGuid():N}@tenancy.test", "Ana Full", "(11) 4444-5555", new DateOnly(1990, 5, 1), "hash",
            UserRole.Editor, tenant.Id, organization.Id, "https://avatar", "es", "dd/MM/yyyy", true, true,
            TenancyTestHost.Now, TenancyTestHost.Now, "123456", expires, "reset", expires, "refresh", expires);
        using var scope = _host.NewScope();
        var repository = scope.Get<IUserRepository>();

        await repository.AddAsync(user);
        Assert.Null(await repository.GetByIdAsync(user.Id));
        await scope.SaveAsync();

        var stored = await repository.GetByIdAsync(user.Id);
        Assert.NotNull(stored);
        Assert.Equal(user.Email, stored.Email);
        Assert.Equal("Ana Full", stored.FullName);
        Assert.Equal("1144445555", stored.Phone);
        Assert.Equal(new DateOnly(1990, 5, 1), stored.BirthDate);
        Assert.Equal("hash", stored.PasswordHash);
        Assert.Equal(UserRole.Editor, stored.Role);
        Assert.Equal(tenant.Id, stored.TenantId);
        Assert.Equal(organization.Id, stored.OrganizationId);
        Assert.Equal("https://avatar", stored.AvatarUrl);
        Assert.Equal("es", stored.Locale);
        Assert.Equal("dd/MM/yyyy", stored.DateFormat);
        Assert.True(stored.IsEmailVerified);
        Assert.True(stored.IsActive);
        Assert.Equal(TenancyTestHost.Now, stored.CreatedAtUtc);
        Assert.Equal(TenancyTestHost.Now, stored.UpdatedAtUtc);
        Assert.Equal("123456", stored.VerificationCode);
        Assert.Equal(expires, stored.VerificationCodeExpiresAtUtc);
        Assert.Equal("reset", stored.PasswordResetToken);
        Assert.Equal(expires, stored.PasswordResetTokenExpiresAtUtc);
        Assert.Equal("refresh", stored.RefreshToken);
        Assert.Equal(expires, stored.RefreshTokenExpiresAtUtc);
        var row = await RowAsync(user.Id);
        Assert.Equal(("editor", "role004"), (row.Role, row.RoleId));
    }

    [Theory]
    [InlineData(UserRole.SystemAdmin, "system_admin", "role001")]
    [InlineData(UserRole.Admin, "admin", "role002")]
    [InlineData(UserRole.Viewer, "viewer", "role003")]
    [InlineData(UserRole.User, "user", "role005")]
    [InlineData(UserRole.Player, "player", "role006")]
    [InlineData((UserRole)99, "viewer", "role003")]
    public async Task Add_StoresTheRoleNameAndRoleId(UserRole role, string expectedRole, string expectedRoleId)
    {
        var user = NewUser(role: role);
        using var scope = _host.NewScope();

        await scope.Get<IUserRepository>().AddAsync(user);
        await scope.SaveAsync();

        var row = await RowAsync(user.Id);
        Assert.Equal((expectedRole, expectedRoleId), (row.Role, row.RoleId));
    }

    [Theory]
    [InlineData("system_admin", "role005", UserRole.SystemAdmin)]
    [InlineData("ADMIN", "role005", UserRole.Admin)]
    [InlineData("editor", "role005", UserRole.Editor)]
    [InlineData("user", "role001", UserRole.User)]
    [InlineData("player", "role005", UserRole.Player)]
    [InlineData("viewer", "role005", UserRole.Viewer)]
    [InlineData("legacy", "role001", UserRole.SystemAdmin)]
    [InlineData("legacy", "role002", UserRole.Admin)]
    [InlineData("legacy", "role003", UserRole.Viewer)]
    [InlineData("legacy", "role004", UserRole.Editor)]
    [InlineData("legacy", "role005", UserRole.User)]
    [InlineData("legacy", "role006", UserRole.Player)]
    [InlineData("legacy", "role999", UserRole.Viewer)]
    public async Task GetById_ReadsTheRoleByName_ThenByRoleId(string role, string roleId, UserRole expected)
    {
        await EnsureCustomRoleAsync();
        var row = UserRow($"{Guid.NewGuid():N}@tenancy.test", role: role, roleId: roleId);
        await _host.InsertAsync(row);
        using var scope = _host.NewScope();

        var user = await scope.Get<IUserRepository>().GetByIdAsync(new UserId(row.Id));

        Assert.Equal(expected, user!.Role);
    }

    [Fact]
    public async Task GetByEmail_AndExistsByEmail_MatchTheTrimmedLowercaseEmail()
    {
        var row = UserRow($"{Guid.NewGuid():N}@tenancy.test");
        await _host.InsertAsync(row);
        using var scope = _host.NewScope();
        var repository = scope.Get<IUserRepository>();
        var typed = $" {row.Email.ToUpperInvariant()}  ";

        Assert.Equal(row.Id, (await repository.GetByEmailAsync(typed))!.Id.Value);
        Assert.True(await repository.ExistsByEmailAsync(typed));
        Assert.Null(await repository.GetByEmailAsync("missing@tenancy.test"));
        Assert.False(await repository.ExistsByEmailAsync("missing@tenancy.test"));
    }

    [Fact]
    public async Task ExistsByPhone_ComparesTheNormalizedPhone()
    {
        var phone = "+54" + Random.Shared.NextInt64(1_000_000_000, 9_999_999_999);
        var row = UserRow($"{Guid.NewGuid():N}@tenancy.test");
        row.Phone = phone;
        await _host.InsertAsync(row);
        using var scope = _host.NewScope();
        var repository = scope.Get<IUserRepository>();

        Assert.True(await repository.ExistsByPhoneAsync($" {phone[..5]} ({phone[5..8]}) {phone[8..10]}-{phone[10..]} "));
        Assert.False(await repository.ExistsByPhoneAsync("+5400000000000"));
        Assert.False(await repository.ExistsByPhoneAsync("   "));
        Assert.False(await repository.ExistsByPhoneAsync("( ) -"));
    }

    [Fact]
    public async Task GetByRefreshToken_MatchesTheTrimmedToken_AndIgnoresBlankTokens()
    {
        var token = Guid.NewGuid().ToString("N");
        var row = UserRow($"{Guid.NewGuid():N}@tenancy.test");
        row.RefreshToken = token;
        await _host.InsertAsync(row);
        using var scope = _host.NewScope();
        var repository = scope.Get<IUserRepository>();

        Assert.Equal(row.Id, (await repository.GetByRefreshTokenAsync($"  {token} "))!.Id.Value);
        Assert.Null(await repository.GetByRefreshTokenAsync("unknown"));
        Assert.Null(await repository.GetByRefreshTokenAsync(" "));
    }

    [Fact]
    public async Task Update_WritesEveryColumnExceptCreatedAt()
    {
        var row = UserRow($"{Guid.NewGuid():N}@tenancy.test");
        await _host.InsertAsync(row);
        var later = TenancyTestHost.Now.AddDays(1);
        var changed = User.Reconstitute(
            new UserId(row.Id), row.Email, "Renamed", "11-22", null, "new-hash", UserRole.Admin, null, null, null, "pt",
            null, true, false, later, later, null, null, null, null, "token", later);
        using var scope = _host.NewScope();

        scope.Get<IUserRepository>().Update(changed);
        await scope.SaveAsync();

        var stored = await RowAsync(changed.Id);
        Assert.Equal("Renamed", stored.FullName);
        Assert.Equal("1122", stored.Phone);
        Assert.Equal("new-hash", stored.PasswordHash);
        Assert.Equal(("admin", "role002"), (stored.Role, stored.RoleId));
        Assert.Equal("pt", stored.Locale);
        Assert.True(stored.IsEmailVerified);
        Assert.False(stored.IsActive);
        Assert.Equal("token", stored.RefreshToken);
        Assert.Equal(later, stored.UpdatedAtUtc);
        Assert.Equal(TenancyTestHost.Now, stored.CreatedAtUtc);
    }

    [Fact]
    public async Task Remove_DeletesTheUserAndItsAssignmentsOnSave()
    {
        var organization = OrganizationRow(Guid.NewGuid());
        var row = UserRow($"{Guid.NewGuid():N}@tenancy.test");
        await _host.InsertAsync(organization, row, AssignmentRow(row.Id, organization.Id));
        using var scope = _host.NewScope();

        await scope.Get<IUserRepository>().RemoveAsync(new UserId(row.Id));
        Assert.True(await UserExistsAsync(row.Id));
        await scope.SaveAsync();

        Assert.False(await UserExistsAsync(row.Id));
        Assert.False(await _host.QueryAsync(c => c.UserOrganizationAssignments.AnyAsync(a => a.UserId == row.Id)));
    }

    [Fact]
    public async Task Remove_UnknownUser_ChangesNothing()
    {
        using var scope = _host.NewScope();

        await scope.Get<IUserRepository>().RemoveAsync(UserId.New());

        Assert.Equal(0, await scope.SaveAsync());
    }

    [Fact]
    public async Task Remove_AfterAddInTheSameUnitOfWork_StoresNothing()
    {
        var user = NewUser();
        using var scope = _host.NewScope();
        var repository = scope.Get<IUserRepository>();

        await repository.AddAsync(user);
        await repository.RemoveAsync(user.Id);
        await scope.SaveAsync();

        Assert.False(await UserExistsAsync(user.Id.Value));
    }

    [Fact]
    public async Task List_WithoutMembership_FiltersCountsAndPagesByEmail()
    {
        var tenant = TenantRow();
        await _host.InsertAsync(
            tenant,
            UserRow("c-list@tenancy.test", "Carla", tenantId: tenant.Id),
            UserRow("a-list@tenancy.test", "Ana", tenantId: tenant.Id),
            UserRow("b-list@tenancy.test", "Bruno", role: "admin", roleId: "role002", tenantId: tenant.Id),
            UserRow("d-list@tenancy.test", "Root", role: "system_admin", roleId: "role001", tenantId: tenant.Id),
            UserRow("e-list@tenancy.test", "Eva", tenantId: tenant.Id, isActive: false),
            UserRow("z-list@tenancy.test", "Foreign"));
        using var scope = _host.NewScope();
        var repository = scope.Get<IUserRepository>();

        var page1 = await repository.ListAsync(new UserQuery(tenant.Id, null, null, null, 1, 2));
        var page3 = await repository.ListAsync(new UserQuery(tenant.Id, null, null, null, 3, 2));
        var firstPage = await repository.ListAsync(new UserQuery(tenant.Id, null, null, null, 0, 2));

        Assert.Equal(5, page1.TotalCount);
        Assert.Equal(["a-list@tenancy.test", "b-list@tenancy.test"], page1.Items.Select(u => u.Email));
        Assert.Equal(["e-list@tenancy.test"], page3.Items.Select(u => u.Email));
        Assert.Equal(page1.Items.Select(u => u.Email), firstPage.Items.Select(u => u.Email));
    }

    [Theory]
    [InlineData("CARLA", null, null, null, null, "c-filter@tenancy.test")]
    [InlineData("b-FILTER", null, null, null, null, "b-filter@tenancy.test")]
    [InlineData("*car%la*", null, null, null, null, "c-filter@tenancy.test")]
    [InlineData("%", null, null, null, null, "a-filter@tenancy.test,b-filter@tenancy.test,c-filter@tenancy.test,d-filter@tenancy.test")]
    [InlineData("_", null, null, null, null, "")]
    [InlineData(null, UserRole.Admin, null, null, null, "b-filter@tenancy.test")]
    [InlineData(null, null, UserRole.SystemAdmin, null, null, "a-filter@tenancy.test,b-filter@tenancy.test,c-filter@tenancy.test")]
    [InlineData(null, UserRole.User, UserRole.SystemAdmin, null, null, "a-filter@tenancy.test,c-filter@tenancy.test")]
    [InlineData(null, null, null, false, null, "c-filter@tenancy.test")]
    [InlineData(null, null, null, true, null, "a-filter@tenancy.test,b-filter@tenancy.test,d-filter@tenancy.test")]
    [InlineData("filter", null, null, null, "global", "a-filter@tenancy.test,b-filter@tenancy.test,c-filter@tenancy.test,d-filter@tenancy.test,z-filter@tenancy.test")]
    [InlineData("filter", null, UserRole.SystemAdmin, null, "global", "a-filter@tenancy.test,b-filter@tenancy.test,c-filter@tenancy.test,z-filter@tenancy.test")]
    public async Task List_WithoutMembership_AppliesSearchRoleExcludedRoleAndActiveFilters(
        string? search, UserRole? role, UserRole? excludeRole, bool? isActive, string? scopeName, string expected)
    {
        var tenant = await SeedFilterUsersAsync();
        using var scope = _host.NewScope();

        var (items, total) = await scope.Get<IUserRepository>().ListAsync(
            new UserQuery(scopeName == "global" ? null : tenant, search, role, isActive, 1, 50, ExcludeRole: excludeRole));

        var emails = items.Select(u => u.Email).Where(e => e.EndsWith("-filter@tenancy.test", StringComparison.Ordinal));
        Assert.Equal(expected, string.Join(",", emails));
        if (scopeName is null)
        {
            Assert.Equal(items.Count, total);
        }
    }

    [Fact]
    public async Task List_ExcludingARoleWithMembership_FailsClosed()
    {
        using var scope = _host.NewScope();

        await Assert.ThrowsAsync<NotSupportedException>(() => scope.Get<IUserRepository>().ListAsync(new UserQuery(
            null, null, null, null, 1, 10, new UserOrganizationMembership(Guid.NewGuid(), null), UserRole.SystemAdmin)));
    }

    private async Task<Guid> SeedFilterUsersAsync()
    {
        var existing = await _host.QueryAsync(c => c.Users.Where(u => u.Email == "a-filter@tenancy.test").Select(u => u.TenantId).SingleOrDefaultAsync());
        if (existing is { } tenantId)
        {
            return tenantId;
        }

        var tenant = TenantRow();
        await _host.InsertAsync(
            tenant,
            UserRow("a-filter@tenancy.test", "Ana", tenantId: tenant.Id),
            UserRow("b-filter@tenancy.test", "Bruno", role: "admin", roleId: "role002", tenantId: tenant.Id),
            UserRow("c-filter@tenancy.test", "Carla", tenantId: tenant.Id, isActive: false),
            UserRow("d-filter@tenancy.test", "Root", role: "system_admin", roleId: "role001", tenantId: tenant.Id),
            UserRow("z-filter@tenancy.test", "Zoe Foreign"));
        return tenant.Id;
    }

    private async Task EnsureCustomRoleAsync()
    {
        if (!await _host.QueryAsync(c => c.Roles.AnyAsync(r => r.Id == "role999")))
        {
            await _host.InsertAsync(new RoleRow
            {
                Id = "role999",
                Name = "custom",
                Description = "Custom role",
                IsActive = true,
                CreatedAtUtc = TenancyTestHost.Now,
                UpdatedAtUtc = TenancyTestHost.Now,
            });
        }
    }

    private Task<UserRow> RowAsync(UserId id) => _host.QueryAsync(c => c.Users.SingleAsync(u => u.Id == id.Value));

    private Task<bool> UserExistsAsync(Guid id) => _host.QueryAsync(c => c.Users.AnyAsync(u => u.Id == id));
}
