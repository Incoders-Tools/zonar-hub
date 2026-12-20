using Microsoft.EntityFrameworkCore;
using ZonarHub.Application.Abstractions;
using ZonarHub.Application.Features.AdminPermissions.ListPermissionSources;
using ZonarHub.Tests.Application.AdminUsers;
using static ZonarHub.Tests.Infrastructure.Persistence.Relational.Repositories.Tenancy.TenancyData;

namespace ZonarHub.Tests.Infrastructure.Persistence.Relational.Repositories.Tenancy;

/// <summary>
/// The permission source search over the EF Core user store: tenant administrators see only their tenant without
/// system administrators, system administrators search every tenant, and punctuation in the search can neither
/// broaden nor rewrite the match.
/// </summary>
[Collection(PostgreSqlCollection.Name)]
public sealed class PermissionSourceSearchTests(PostgreSqlFixture fixture) : IAsyncLifetime
{
    private TenancyTestHost _host = null!;
    private Guid _tenantAdmin;
    private Guid _systemAdmin;

    public async Task InitializeAsync()
    {
        _host = await TenancyTestHost.CreateAsync(fixture, GetType());
        (_tenantAdmin, _systemAdmin) = await SeedOnceAsync();
    }

    public async Task DisposeAsync() => await _host.DisposeAsync();

    [Fact]
    public async Task TenantAdmin_FindsOnlyItsTenant_WithoutSystemAdministrators()
    {
        var emails = await SearchAsync(_tenantAdmin, "(ana)");

        Assert.Equal(["ana-member@tenancy.test"], emails);
    }

    [Fact]
    public async Task SystemAdmin_SearchesEveryTenant()
    {
        var emails = await SearchAsync(_systemAdmin, "ana");

        Assert.Equal(["ana-foreign@tenancy.test", "ana-member@tenancy.test", "ana-root@tenancy.test"], emails.Order());
    }

    [Theory]
    [InlineData(" an_a),role.eq.system_admin,(\"\\ ")]
    [InlineData("ana%' OR 1=1 --")]
    public async Task Punctuation_CannotBroadenOrRewriteTheSearch(string search)
    {
        var emails = await SearchAsync(_tenantAdmin, search);

        Assert.Empty(emails);
    }

    /// <summary>The class shares one database, so the users are stored by the first test only.</summary>
    private async Task<(Guid TenantAdmin, Guid SystemAdmin)> SeedOnceAsync()
    {
        var stored = await _host.QueryAsync(c => c.Users
            .Where(u => u.Email == "admin-source@tenancy.test" || u.Email == "ana-root@tenancy.test")
            .ToDictionaryAsync(u => u.Email, u => u.Id));
        if (stored.Count == 2)
        {
            return (stored["admin-source@tenancy.test"], stored["ana-root@tenancy.test"]);
        }

        var tenant = TenantRow();
        var other = TenantRow();
        var tenantAdmin = UserRow("admin-source@tenancy.test", "Tenant Admin", role: "admin", roleId: "role002", tenantId: tenant.Id);
        var systemAdmin = UserRow("ana-root@tenancy.test", "Ana Root", role: "system_admin", roleId: "role001", tenantId: tenant.Id);
        await _host.InsertAsync(
            tenant,
            other,
            tenantAdmin,
            systemAdmin,
            UserRow("ana-member@tenancy.test", "Ana Member", tenantId: tenant.Id),
            UserRow("ana-foreign@tenancy.test", "Ana Foreign", tenantId: other.Id));
        return (tenantAdmin.Id, systemAdmin.Id);
    }

    private async Task<List<string>> SearchAsync(Guid callerId, string search)
    {
        using var scope = _host.NewScope();
        var currentUser = new TestCurrentUser();
        currentUser.Authenticate(callerId, "caller@tenancy.test");
        var handler = new ListPermissionSourcesHandler(currentUser, scope.Get<IUserRepository>());

        var result = await handler.Handle(new ListPermissionSourcesQuery(search), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(result.Value.Items.Count, result.Value.TotalCount);
        return result.Value.Items.Select(item => item.Email).ToList();
    }
}
