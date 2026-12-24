using Microsoft.Extensions.DependencyInjection;
using ZonarHub.Application.Abstractions;
using ZonarHub.Application.Features.AdminDashboard.GetSummary;
using ZonarHub.Tests.Application.AdminUsers;
using ZonarHub.Infrastructure.Persistence.Relational.Rows;
using ZonarHub.Tests.Infrastructure.Persistence.Relational;
using ZonarHub.Tests.Infrastructure.Persistence.Relational.Repositories.Registrations;
using ZonarHub.Tests.Infrastructure.Persistence.Relational.Repositories.Tenancy;
using ZonarHub.Tests.Infrastructure.Persistence.Relational.Repositories.VenueAndTournament;

namespace ZonarHub.Tests.Application.AdminDashboard;

/// <summary>
/// The summary over the production EF Core repositories, which share one scoped <c>DbContext</c> per request.
/// EF Core rejects a second query on a context while another is running, so the handler must await them in turn.
/// </summary>
[Collection(PostgreSqlCollection.Name)]
public sealed class AdminDashboardSummaryRelationalTests(PostgreSqlFixture fixture)
{
    [Fact]
    public async Task GetSummary_OverTheScopedDbContext_RunsEveryQueryAndCountsTheOrganization()
    {
        await using var host = await TenancyTestHost.CreateAsync(fixture, GetType());
        var tenant = TenancyData.TenantRow();
        var organization = TenancyData.OrganizationRow(tenant.Id);
        var complexA = VenueData.Complex(organization.Id, "A");
        var complexB = VenueData.Complex(organization.Id, "B");
        var admin = TenancyData.UserRow("admin@dashboard.test", role: "admin", roleId: "role002", tenantId: tenant.Id, organizationId: organization.Id);
        await host.InsertAsync(tenant, organization);
        await host.InsertAsync(
            complexA,
            complexB,
            VenueData.Court(complexA.Id, "A1"),
            VenueData.Court(complexA.Id, "A2"),
            VenueData.Court(complexB.Id, "B1"),
            TestRows.Tournament(organization.Id, []),
            admin,
            TenancyData.UserRow("player@dashboard.test", role: "player", roleId: "role006", tenantId: tenant.Id, organizationId: organization.Id),
            RegistrationTestData.NewPlayer(organization.Id, 1),
            RegistrationTestData.NewPlayer(organization.Id, 2),
            Inactive(RegistrationTestData.NewPlayer(organization.Id, 3)),
            Pending(RegistrationTestData.NewPlayer(organization.Id, 4)));

        using var scope = host.NewScope();
        var currentUser = new TestCurrentUser();
        currentUser.Authenticate(admin.Id, admin.Email);
        var handler = ActivatorUtilities.CreateInstance<GetAdminDashboardSummaryHandler>(
            scope.Get<IServiceProvider>(), (ICurrentUser)currentUser);

        var result = await handler.Handle(new GetAdminDashboardSummaryQuery(organization.Id), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(1, result.Value.TotalTournaments);
        Assert.Equal(2, result.Value.ComplexCount);
        Assert.Equal(3, result.Value.CourtCount);
        Assert.Equal(1, result.Value.AdminCount);
        Assert.Equal(2, result.Value.TotalPlayers);
        Assert.Equal(0, result.Value.TotalRegistrations);
        Assert.Equal(0, result.Value.ActiveSportsCount);
    }

    private static PlayerRow Inactive(PlayerRow row)
    {
        row.IsActive = false;
        return row;
    }

    private static PlayerRow Pending(PlayerRow row)
    {
        row.Status = "pending_approval";
        row.PendingSinceUtc = row.CreatedAtUtc;
        return row;
    }
}
