using ZonarHub.Application.Abstractions;
using ZonarHub.Application.Features.AdminPermissions.GetUserPermissions;
using ZonarHub.Domain.Users;
using ZonarHub.Tests.Application.AdminUsers;

namespace ZonarHub.Tests.Application.AdminPermissions;

/// <summary>
/// The modalities catalog (S11) and the plans tool (S13) belong to system administrators only: no other role receives
/// them by default, and permissions stored before they became restricted no longer grant them.
/// </summary>
public class SystemAdminOnlyCatalogToolsTests
{
    private static readonly DateTime Now = new(2026, 12, 22, 8, 0, 0, DateTimeKind.Utc);
    private static readonly string[] RestrictedTools = ["tournament-modalities", "plans"];

    [Theory]
    [InlineData(UserRole.Admin)]
    [InlineData(UserRole.Editor)]
    [InlineData(UserRole.Viewer)]
    public async Task Defaults_OfEveryOtherRole_LeaveOutModalitiesAndPlans(UserRole role)
    {
        var h = new AdminUsersTestHarness(Now);

        var defaults = await h.PermissionService.GetDefaultToolKeysAsync(role);

        Assert.DoesNotContain(defaults, RestrictedTools.Contains);
    }

    [Fact]
    public async Task Defaults_OfAnAdmin_KeepTheOtherCatalogAndSystemTools()
    {
        var h = new AdminUsersTestHarness(Now);

        var defaults = await h.PermissionService.GetDefaultToolKeysAsync(UserRole.Admin);

        Assert.Contains("sports", defaults);
        Assert.Contains("tournament-statuses", defaults);
        Assert.Contains("billing", defaults);
        Assert.Contains("organizations", defaults);
    }

    [Fact]
    public async Task SystemAdmin_StillReceivesModalitiesAndPlans()
    {
        var h = new AdminUsersTestHarness(Now);
        var root = await h.SeedUserAsync(UserRole.SystemAdmin, tenantId: null, "root@zonarhub.dev", "Root");

        var tools = await h.PermissionService.GetEffectiveToolKeysAsync(root, organizationId: null);

        Assert.Contains("tournament-modalities", tools);
        Assert.Contains("plans", tools);
    }

    [Fact]
    public async Task StoredPermissions_OfAnAdmin_NoLongerGrantModalitiesOrPlans()
    {
        var h = new AdminUsersTestHarness(Now);
        var tenantId = Guid.NewGuid();
        var organization = await h.SeedOrganizationAsync(tenantId, "Club");
        var admin = await SeedAdminInAsync(h, tenantId, organization.Id.Value);
        await h.UserPermissions.SetPermissionsAsync(
            admin.Id.Value,
            [
                new UserOrganizationPermission(organization.Id.Value, "tournaments"),
                new UserOrganizationPermission(organization.Id.Value, "tournament-modalities"),
                new UserOrganizationPermission(organization.Id.Value, "plans"),
            ]);

        var tools = await h.PermissionService.GetEffectiveToolKeysAsync(admin, organization.Id.Value);

        Assert.Equal(["tournaments"], tools);
        Assert.False(await h.PermissionService.HasToolAsync(admin, organization.Id.Value, "tournament-modalities"));
        Assert.False(await h.PermissionService.HasToolAsync(admin, organization.Id.Value, "plans"));
    }

    [Fact]
    public async Task UserPermissionMatrix_OfANonSystemAdmin_HidesStoredModalitiesAndPlans()
    {
        var h = new AdminUsersTestHarness(Now);
        var tenantId = Guid.NewGuid();
        var organization = await h.SeedOrganizationAsync(tenantId, "Club");
        var caller = await h.SeedUserAsync(UserRole.Admin, tenantId, "owner@zonarhub.dev", "Owner");
        var target = await SeedAdminInAsync(h, tenantId, organization.Id.Value);
        await h.UserPermissions.SetPermissionsAsync(
            target.Id.Value,
            [
                new UserOrganizationPermission(organization.Id.Value, "tournaments"),
                new UserOrganizationPermission(organization.Id.Value, "plans"),
                new UserOrganizationPermission(organization.Id.Value, "tournament-modalities"),
            ]);
        h.CurrentUser.Authenticate(caller.Id.Value, caller.Email);

        var result = await GetAdminUserPermissionsScopeTests.Handler(h)
            .Handle(new GetAdminUserPermissionsQuery(target.Id.Value), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var matrix = Assert.Single(result.Value.PermissionsByOrganization);
        Assert.Equal(["tournaments"], matrix.ToolKeys);
    }

    [Fact]
    public async Task UserPermissionMatrix_OfASystemAdmin_KeepsItsStoredRestrictedTools()
    {
        var h = new AdminUsersTestHarness(Now);
        var tenantId = Guid.NewGuid();
        var organization = await h.SeedOrganizationAsync(tenantId, "Club");
        var caller = await h.SeedUserAsync(UserRole.SystemAdmin, tenantId: null, "root@zonarhub.dev", "Root");
        var target = await h.SeedUserAsync(UserRole.SystemAdmin, tenantId, "ops@zonarhub.dev", "Ops");
        Assert.True(target.AssignOrganization(organization.Id.Value, Now).IsSuccess);
        h.Users.Update(target);
        await h.UserPermissions.SetPermissionsAsync(
            target.Id.Value,
            [
                new UserOrganizationPermission(organization.Id.Value, "plans"),
                new UserOrganizationPermission(organization.Id.Value, "tournament-modalities"),
            ]);
        h.CurrentUser.Authenticate(caller.Id.Value, caller.Email);

        var result = await GetAdminUserPermissionsScopeTests.Handler(h)
            .Handle(new GetAdminUserPermissionsQuery(target.Id.Value), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(["plans", "tournament-modalities"], Assert.Single(result.Value.PermissionsByOrganization).ToolKeys);
    }

    private static async Task<User> SeedAdminInAsync(AdminUsersTestHarness h, Guid tenantId, Guid organizationId)
    {
        var admin = await h.SeedUserAsync(UserRole.Admin, tenantId, $"admin-{Guid.NewGuid():N}@zonarhub.dev", "Admin");
        Assert.True(admin.AssignOrganization(organizationId, Now).IsSuccess);
        h.Users.Update(admin);
        return admin;
    }
}
