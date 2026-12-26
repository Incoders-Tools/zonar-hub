using ZonarHub.Application.Features.AdminTournaments;
using ZonarHub.Domain.Organizations;
using ZonarHub.Domain.Plans;
using ZonarHub.Domain.Users;
using static ZonarHub.Tests.Application.AdminTournaments.AdminTournamentsItemAccessTests;

namespace ZonarHub.Tests.Application.AdminTournaments;

/// <summary>
/// The organization plan's monthly tournament limit on create and update (initial plan: one tournament per calendar
/// month). A tournament occupies every month its dates touch; cancelled tournaments never count; an update that keeps the
/// dates (and does not un-cancel) is never refused; system administrators and unlimited plans are never refused.
/// </summary>
public class AdminTournamentsPlanLimitTests
{
    private static readonly DateTime Now = new(2026, 5, 1, 8, 0, 0, DateTimeKind.Utc);

    private static DateOnly D(int month, int day) => new(2026, month, day);

    [Fact]
    public async Task Create_InAFreeMonth_Succeeds()
    {
        var (h, org) = await TenantAdminWithOrganizationAsync();
        h.Tournaments.Seed(org, "June Open", startDate: D(6, 1), endDate: D(6, 2));

        var result = await h.Create.Handle(CreateCommand(org) with { StartDate = D(7, 10), EndDate = D(7, 12) }, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Single(h.Tournaments.Added);
    }

    [Fact]
    public async Task Create_SecondTournamentInTheSameMonth_IsRefusedWithoutPersisting()
    {
        var (h, org) = await TenantAdminWithOrganizationAsync();
        h.Tournaments.Seed(org, "June Open", startDate: D(6, 1), endDate: D(6, 2));

        var result = await h.Create.Handle(CreateCommand(org) with { StartDate = D(6, 20), EndDate = D(6, 21) }, CancellationToken.None);

        Assert.Equal(AdminTournamentErrors.PlanMonthLimit, result.Error);
        Assert.Equal(("tournaments.plan_month_limit", "tournaments.errors.plan_month_limit"), (result.Error.Code, result.Error.MessageKey));
        Assert.Equal(ZonarHub.Domain.Common.ErrorType.Conflict, result.Error.Type);
        Assert.Empty(h.Tournaments.Added);
    }

    [Fact]
    public async Task Create_SpanningTwoMonths_AgainstATournamentInTheSecondMonth_IsRefused()
    {
        var (h, org) = await TenantAdminWithOrganizationAsync();
        h.Tournaments.Seed(org, "July Open", startDate: D(7, 10), endDate: D(7, 12));

        var result = await h.Create.Handle(CreateCommand(org) with { StartDate = D(6, 28), EndDate = D(7, 2) }, CancellationToken.None);

        Assert.Equal(AdminTournamentErrors.PlanMonthLimit, result.Error);
        Assert.Empty(h.Tournaments.Added);
    }

    [Fact]
    public async Task Create_InAMonthWithACancelledTournament_Succeeds()
    {
        var (h, org) = await TenantAdminWithOrganizationAsync();
        h.Tournaments.Seed(org, "Cancelled Open", startDate: D(6, 1), endDate: D(6, 2), status: "cancelled");

        var result = await h.Create.Handle(CreateCommand(org) with { StartDate = D(6, 20), EndDate = D(6, 21) }, CancellationToken.None);

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task Create_ACancelledTournamentInAnOccupiedMonth_Succeeds()
    {
        var (h, org) = await TenantAdminWithOrganizationAsync();
        h.Tournaments.Seed(org, "June Open", startDate: D(6, 1), endDate: D(6, 2));

        var result = await h.Create.Handle(
            CreateCommand(org) with { StartDate = D(6, 20), EndDate = D(6, 21), Status = "cancelled" }, CancellationToken.None);

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task Create_InAMonthOccupiedByAnotherOrganization_Succeeds()
    {
        var (h, org) = await TenantAdminWithOrganizationAsync();
        var other = await h.Users.SeedOrganizationAsync(Guid.NewGuid(), "Other Org");
        h.Tournaments.Seed(other.Id.Value, "Their June Open", startDate: D(6, 1), endDate: D(6, 2));

        var result = await h.Create.Handle(CreateCommand(org) with { StartDate = D(6, 20), EndDate = D(6, 21) }, CancellationToken.None);

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task Create_SystemAdministrator_IsExempt()
    {
        var h = new AdminTournamentsListTestHarness(Now);
        var org = (await h.Users.SeedOrganizationAsync(Guid.NewGuid(), "Org A")).Id.Value;
        h.Tournaments.Seed(org, "June Open", startDate: D(6, 1), endDate: D(6, 2));
        await AuthenticateAsync(h, UserRole.SystemAdmin, tenantId: null);

        var result = await h.Create.Handle(CreateCommand(org) with { StartDate = D(6, 20), EndDate = D(6, 21) }, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Single(h.Tournaments.Added);
    }

    [Fact]
    public async Task Create_UnlimitedPlan_Succeeds()
    {
        var (h, org) = await TenantAdminWithOrganizationAsync(Plan.Reconstitute(new PlanId(Guid.NewGuid()), "pro", "Pro", null));
        h.Tournaments.Seed(org, "June Open", startDate: D(6, 1), endDate: D(6, 2));
        h.Tournaments.Seed(org, "June Cup", startDate: D(6, 10), endDate: D(6, 11));

        var result = await h.Create.Handle(CreateCommand(org) with { StartDate = D(6, 20), EndDate = D(6, 21) }, CancellationToken.None);

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task Create_PlanOfTwo_AcceptsTheSecondAndRefusesTheThird()
    {
        var (h, org) = await TenantAdminWithOrganizationAsync(Plan.Reconstitute(new PlanId(Guid.NewGuid()), "duo", "Duo", 2));
        h.Tournaments.Seed(org, "June Open", startDate: D(6, 1), endDate: D(6, 2));

        var second = await h.Create.Handle(CreateCommand(org) with { StartDate = D(6, 10), EndDate = D(6, 11) }, CancellationToken.None);
        var third = await h.Create.Handle(CreateCommand(org) with { StartDate = D(6, 20), EndDate = D(6, 21) }, CancellationToken.None);

        Assert.True(second.IsSuccess);
        Assert.Equal(AdminTournamentErrors.PlanMonthLimit, third.Error);
        Assert.Single(h.Tournaments.Added);
    }

    [Fact]
    public async Task Update_WithoutChangingTheDates_OfAnAlreadyOverlappingPair_Succeeds()
    {
        var (h, org) = await TenantAdminWithOrganizationAsync();
        h.Tournaments.Seed(org, "June Open", startDate: D(6, 1), endDate: D(6, 2));
        var second = h.Tournaments.Seed(org, "June Cup", startDate: D(6, 10), endDate: D(6, 12));

        var result = await h.Update.Handle(
            UpdateCommand(second.Id) with { StartDate = D(6, 10), EndDate = D(6, 12) }, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("Renamed Open", Assert.Single(h.Tournaments.Updated).Name);
    }

    [Fact]
    public async Task Update_MovingIntoAnOccupiedMonth_IsRefusedWithoutWriting()
    {
        var (h, org) = await TenantAdminWithOrganizationAsync();
        h.Tournaments.Seed(org, "June Open", startDate: D(6, 1), endDate: D(6, 2));
        var july = h.Tournaments.Seed(org, "July Open", startDate: D(7, 1), endDate: D(7, 2));

        var result = await h.Update.Handle(
            UpdateCommand(july.Id) with { StartDate = D(6, 20), EndDate = D(6, 21) }, CancellationToken.None);

        Assert.Equal(AdminTournamentErrors.PlanMonthLimit, result.Error);
        Assert.Empty(h.Tournaments.Updated);
    }

    [Fact]
    public async Task Update_MovingWithinItsOwnMonth_DoesNotCountItself()
    {
        var (h, org) = await TenantAdminWithOrganizationAsync();
        var june = h.Tournaments.Seed(org, "June Open", startDate: D(6, 1), endDate: D(6, 2));

        var result = await h.Update.Handle(
            UpdateCommand(june.Id) with { StartDate = D(6, 20), EndDate = D(6, 21) }, CancellationToken.None);

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task Update_UncancellingIntoAnOccupiedMonth_IsRefused()
    {
        var (h, org) = await TenantAdminWithOrganizationAsync();
        h.Tournaments.Seed(org, "June Open", startDate: D(6, 1), endDate: D(6, 2));
        var cancelled = h.Tournaments.Seed(org, "June Cup", startDate: D(6, 10), endDate: D(6, 11), status: "cancelled");

        var result = await h.Update.Handle(
            UpdateCommand(cancelled.Id) with { StartDate = D(6, 10), EndDate = D(6, 11), Status = "upcoming" }, CancellationToken.None);

        Assert.Equal(AdminTournamentErrors.PlanMonthLimit, result.Error);
        Assert.Empty(h.Tournaments.Updated);
    }

    [Fact]
    public async Task Update_MovingIntoAnOccupiedMonthWhileCancelling_Succeeds()
    {
        var (h, org) = await TenantAdminWithOrganizationAsync();
        h.Tournaments.Seed(org, "June Open", startDate: D(6, 1), endDate: D(6, 2));
        var july = h.Tournaments.Seed(org, "July Open", startDate: D(7, 1), endDate: D(7, 2));

        var result = await h.Update.Handle(
            UpdateCommand(july.Id) with { StartDate = D(6, 20), EndDate = D(6, 21), Status = "cancelled" }, CancellationToken.None);

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task Update_SystemAdministrator_MovingIntoAnOccupiedMonth_IsExempt()
    {
        var h = new AdminTournamentsListTestHarness(Now);
        var org = (await h.Users.SeedOrganizationAsync(Guid.NewGuid(), "Org A")).Id.Value;
        h.Tournaments.Seed(org, "June Open", startDate: D(6, 1), endDate: D(6, 2));
        var july = h.Tournaments.Seed(org, "July Open", startDate: D(7, 1), endDate: D(7, 2));
        await AuthenticateAsync(h, UserRole.SystemAdmin, tenantId: null);

        var result = await h.Update.Handle(
            UpdateCommand(july.Id) with { StartDate = D(6, 20), EndDate = D(6, 21) }, CancellationToken.None);

        Assert.True(result.IsSuccess);
    }

    private static async Task<(AdminTournamentsListTestHarness Harness, Guid OrganizationId)> TenantAdminWithOrganizationAsync(
        Plan? plan = null)
    {
        var h = new AdminTournamentsListTestHarness(Now);
        var tenant = Guid.NewGuid();
        Guid organizationId;
        if (plan is null)
        {
            organizationId = (await h.Users.SeedOrganizationAsync(tenant, "Org A")).Id.Value;
        }
        else
        {
            var organization = Organization.Reconstitute(
                OrganizationId.New(), tenant, "Org A", null, null, OrganizationType.Estandar, null, true,
                Guid.NewGuid(), Now, Now, plan: plan);
            await h.Users.Organizations.AddAsync(organization, CancellationToken.None);
            organizationId = organization.Id.Value;
        }

        await AuthenticateAsync(h, UserRole.Admin, tenant);
        return (h, organizationId);
    }
}
