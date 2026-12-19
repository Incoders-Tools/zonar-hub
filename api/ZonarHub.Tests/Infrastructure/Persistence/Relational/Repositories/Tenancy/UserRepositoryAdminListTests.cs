using Microsoft.EntityFrameworkCore;
using ZonarHub.Application.Abstractions;
using ZonarHub.Domain.Users;
using static ZonarHub.Tests.Infrastructure.Persistence.Relational.Repositories.Tenancy.TenancyData;

namespace ZonarHub.Tests.Infrastructure.Persistence.Relational.Repositories.Tenancy;

/// <summary>
/// The organization membership list of <see cref="IUserRepository.ListAsync"/>: every case of the former SQL test
/// <c>supabase/tests/list_admin_users_by_organization.sql</c>, over the same data. Offsets and limits of the SQL
/// cases are expressed as page and page size.
/// </summary>
[Collection(PostgreSqlCollection.Name)]
public sealed class UserRepositoryAdminListTests(PostgreSqlFixture fixture) : IAsyncLifetime
{
    private static readonly Guid TenantOne = Guid.Parse("e1000000-0000-0000-0000-000000000000");
    private static readonly Guid TenantTwo = Guid.Parse("e2000000-0000-0000-0000-000000000000");
    private static readonly Guid OrgOne = Guid.Parse("f1000000-0000-0000-0000-000000000000");
    private static readonly Guid OrgTwo = Guid.Parse("f2000000-0000-0000-0000-000000000000");
    private static readonly Guid OrgThree = Guid.Parse("f3000000-0000-0000-0000-000000000000");
    private static readonly Guid OrgFour = Guid.Parse("f4000000-0000-0000-0000-000000000000");

    private TenancyTestHost _host = null!;

    public async Task InitializeAsync()
    {
        _host = await TenancyTestHost.CreateAsync(fixture, GetType());
        if (!await _host.QueryAsync(c => c.Tenants.AnyAsync(t => t.Id == TenantOne)))
        {
            await SeedAsync();
        }
    }

    public async Task DisposeAsync() => await _host.DisposeAsync();

    [Fact]
    public async Task SystemAdminMembership_ListsPrimaryOrAssignedOnce_AsCompleteUsers()
    {
        var (items, total) = await ListAsync(OrgOne, null, null, null, null, null, 1, 50);

        Assert.Equal(6, total);
        Assert.Equal("a,b,c,g,h,x", Emails(items));
        var ana = items[0];
        Assert.Equal(User(1), ana.Id.Value);
        Assert.Equal("hash-a", ana.PasswordHash);
        Assert.Equal(UserRole.Admin, ana.Role);
        Assert.Equal(TenantOne, ana.TenantId);
        Assert.Equal(OrgOne, ana.OrganizationId);
        Assert.Equal(TenancyTestHost.Now, ana.CreatedAtUtc);
    }

    [Theory]
    [InlineData(1, "a,b")]
    [InlineData(2, "c,g")]
    [InlineData(3, "h,x")]
    [InlineData(21, "")]
    public async Task Paging_HappensAfterFiltering_AndTheCountStaysAccurate(int page, string expected)
    {
        var (items, total) = await ListAsync(OrgOne, null, null, null, null, null, page, 2);

        Assert.Equal(6, total);
        Assert.Equal(expected, Emails(items));
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public async Task Membership_MatchesTheFormerSqlFunction(ListCase c)
    {
        var (items, total) = await ListAsync(c.Organization, c.Tenant, c.Unassigned, c.Search, c.Role, c.IsActive, c.Page, c.PageSize);

        Assert.True(c.ExpectedTotal == total, $"{c.Label}: expected total {c.ExpectedTotal}, got {total}");
        Assert.Equal(c.ExpectedEmails, Emails(items));
    }

    public sealed record ListCase(
        string Label, Guid Organization, Guid? Tenant, Guid? Unassigned, string? Search, UserRole? Role, bool? IsActive,
        int Page, int PageSize, int ExpectedTotal, string ExpectedEmails)
    {
        public override string ToString() => Label;
    }

    public static TheoryData<ListCase> Cases => new()
    {
        // Multi-organization user appears in both organizations.
        new ListCase("second organization", OrgTwo, null, null, null, null, null, 1, 50, 3, "b,d,f"),
        // Tenant isolation drops the cross-tenant assignee.
        new ListCase("tenant filter", OrgOne, TenantOne, null, null, null, null, 1, 50, 5, "a,b,c,g,h"),
        // Tenant admin exception adds only truly unassigned users of that tenant.
        new ListCase("tenant admin unassigned", OrgOne, TenantOne, TenantOne, null, null, null, 1, 50, 6, "a,b,c,e,g,h"),
        new ListCase("tenant admin unassigned paged", OrgOne, TenantOne, TenantOne, null, null, null, 4, 1, 6, "e"),
        // Search is case-insensitive and treats LIKE wildcards literally.
        new ListCase("search name", OrgOne, null, null, "MULTI", null, null, 1, 50, 1, "b"),
        new ListCase("search email", OrgOne, null, null, " X@AUS ", null, null, 1, 50, 1, "x"),
        new ListCase("search percent", OrgOne, null, null, "%", null, null, 1, 50, 1, "h"),
        new ListCase("search underscore", OrgOne, null, null, "_", null, null, 1, 50, 0, ""),
        new ListCase("blank search", OrgOne, TenantOne, null, "   ", null, null, 1, 50, 5, "a,b,c,g,h"),
        // Role and active filters combine with membership.
        new ListCase("role filter", OrgOne, null, null, null, UserRole.Viewer, null, 1, 50, 1, "g"),
        new ListCase("inactive filter", OrgOne, null, null, null, null, false, 1, 50, 1, "g"),
        new ListCase("active filter", OrgOne, TenantOne, TenantOne, null, UserRole.User, true, 1, 50, 4, "b,c,e,h"),
        // Tenant-scoped lists exclude same-tenant system admins before counting and paging;
        // the unscoped system admin list keeps them.
        new ListCase("sysadmin sees system admins", OrgFour, null, null, null, null, null, 1, 50, 4, "k,l,m,n"),
        new ListCase("sysadmin system admin role", OrgFour, null, null, null, UserRole.SystemAdmin, null, 1, 50, 2, "k,l"),
        new ListCase("tenant filter hides system admins", OrgFour, TenantOne, null, null, null, null, 1, 50, 2, "m,n"),
        new ListCase("tenant admin hides system admins page 1", OrgFour, TenantOne, TenantOne, null, null, null, 1, 2, 3, "e,m"),
        new ListCase("tenant admin hides system admins page 2", OrgFour, TenantOne, TenantOne, null, null, null, 2, 2, 3, "n"),
        new ListCase("tenant admin system admin role", OrgFour, TenantOne, TenantOne, null, UserRole.SystemAdmin, null, 1, 50, 0, ""),
        new ListCase("tenant admin system admin search", OrgFour, TenantOne, TenantOne, "root", null, null, 1, 50, 0, ""),
    };

    [Fact]
    public async Task NonPositivePage_ReadsTheFirstPage()
    {
        var (items, _) = await ListAsync(OrgOne, null, null, null, null, null, -1, 2);

        Assert.Equal("a,b", Emails(items));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public async Task EmptyPageSize_IsRejected_InsteadOfReturningAnUnboundedList(int pageSize)
    {
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => ListAsync(OrgOne, null, null, null, null, null, 1, pageSize));
    }

    private async Task<(IReadOnlyList<ZonarHub.Domain.Users.User> Items, int TotalCount)> ListAsync(
        Guid organization, Guid? tenant, Guid? unassigned, string? search, UserRole? role, bool? isActive, int page, int pageSize)
    {
        using var scope = _host.NewScope();
        return await scope.Get<IUserRepository>().ListAsync(new UserQuery(
            tenant, search, role, isActive, page, pageSize, new UserOrganizationMembership(organization, unassigned)));
    }

    private static string Emails(IEnumerable<ZonarHub.Domain.Users.User> users) =>
        string.Join(",", users.Select(u => u.Email.Split('@')[0]));

    private static Guid User(int number) => Guid.Parse($"d0000000-0000-0000-0000-{number:D12}");

    private async Task SeedAsync()
    {
        var creatorOne = Guid.Parse("e1000000-0000-0000-0000-000000000001");
        var creatorTwo = Guid.Parse("e2000000-0000-0000-0000-000000000001");

        await _host.InsertAsync(
            TenantRow(TenantOne, "aus-tenant-one"),
            TenantRow(TenantTwo, "aus-tenant-two"),
            WithCreator(OrganizationRow(TenantOne, "Org one", OrgOne), creatorOne),
            WithCreator(OrganizationRow(TenantOne, "Org two", OrgTwo), creatorOne),
            WithCreator(OrganizationRow(TenantTwo, "Org three", OrgThree), creatorTwo),
            WithCreator(OrganizationRow(TenantOne, "Org four", OrgFour), creatorOne));

        // Tenant one: primary, secondary, assignment-only, other-org, unassigned, assigned-elsewhere,
        // inactive viewer, and a literal wildcard name. Tenant two: cross-tenant assignee and unassigned.
        // Org four mixes same-tenant system admins (primary, assignment-only, unassigned) with members.
        await _host.InsertAsync(
            Member(1, "a", "Ana Primary", "admin", "role002", TenantOne, OrgOne),
            Member(2, "b", "Bruno Multi", "user", "role005", TenantOne, OrgTwo),
            Member(3, "c", "Carla Assigned", "user", "role005", TenantOne, null),
            Member(4, "d", "Dario Other", "user", "role005", TenantOne, OrgTwo),
            Member(5, "e", "Eva Unassigned", "user", "role005", TenantOne, null),
            Member(6, "f", "Fede Elsewhere", "user", "role005", TenantOne, null),
            Member(7, "g", "Gina Inactive", "viewer", "role003", TenantOne, OrgOne, isActive: false),
            Member(8, "h", "100% Pro", "user", "role005", TenantOne, OrgOne),
            Member(9, "x", "Xavi Foreign", "user", "role005", TenantTwo, OrgThree),
            Member(10, "y", "Yago Unassigned", "user", "role005", TenantTwo, null),
            Member(11, "j", "Juan Root Unassigned", "system_admin", "role001", TenantOne, null),
            Member(12, "k", "Kim Root Primary", "system_admin", "role001", TenantOne, OrgFour),
            Member(13, "l", "Lia Root Assigned", "system_admin", "role001", TenantOne, null),
            Member(14, "m", "Mia Primary", "user", "role005", TenantOne, OrgFour),
            Member(15, "n", "Nora Assigned", "user", "role005", TenantOne, null));

        await _host.InsertAsync(
            AssignmentRow(User(1), OrgOne),
            AssignmentRow(User(2), OrgOne),
            AssignmentRow(User(2), OrgTwo),
            AssignmentRow(User(3), OrgOne),
            AssignmentRow(User(6), OrgTwo),
            AssignmentRow(User(9), OrgOne),
            AssignmentRow(User(13), OrgFour),
            AssignmentRow(User(15), OrgFour));
    }

    private static ZonarHub.Infrastructure.Persistence.Relational.Rows.OrganizationRow WithCreator(
        ZonarHub.Infrastructure.Persistence.Relational.Rows.OrganizationRow row, Guid creator)
    {
        row.CreatedByUserId = creator;
        return row;
    }

    private static ZonarHub.Infrastructure.Persistence.Relational.Rows.UserRow Member(
        int number, string letter, string fullName, string role, string roleId, Guid tenant, Guid? organization, bool isActive = true)
    {
        var row = UserRow($"{letter}@aus.test", fullName, role, roleId, tenant, organization, isActive, User(number));
        row.PasswordHash = $"hash-{letter}";
        return row;
    }
}
