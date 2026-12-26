using MediatR;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using ZonarHub.ApiService.Endpoints.Admin.Circuit.Tournaments;
using ZonarHub.Application.Features.AdminTournaments;
using ZonarHub.Application.Features.AdminTournaments.Create;
using ZonarHub.Application.Features.AdminTournaments.Update;
using ZonarHub.Domain.Plans;
using ZonarHub.Domain.Users;
using ZonarHub.Tests.Infrastructure.Persistence.Relational;
using static ZonarHub.Tests.Application.AdminTournaments.AdminTournamentsItemAccessTests;

namespace ZonarHub.Tests.Application.AdminTournaments;

public class AdminTournamentsPlanLimitBoundaryTests
{
    private static readonly DateTime Now = new(2026, 5, 1, 8, 0, 0, DateTimeKind.Utc);

    private static async Task<(AdminTournamentsListTestHarness H, Guid Org)> TenantAsync(UserRole role = UserRole.Admin)
    {
        var h = new AdminTournamentsListTestHarness(Now);
        var tenant = Guid.NewGuid();
        var org = (await h.Users.SeedOrganizationAsync(tenant, "Org A")).Id.Value;
        await AuthenticateAsync(h, role, tenant);
        return (h, org);
    }

    [Fact]
    public async Task Endpoint_Create_OccupiedMonth_Returns409WithCodeAndMessageKey()
    {
        var (h, org) = await TenantAsync();
        h.Tournaments.Seed(org, "June Open", startDate: new(2026, 6, 1), endDate: new(2026, 6, 2));

        var result = await AdminTournamentsEndpointsExtensions.CreateAsync(
            new CreateTournamentRequest(org, "Open Cup", null, null, Guid.NewGuid(), null, null, null, null, null, null,
                new DateOnly(2026, 6, 20), new DateOnly(2026, 6, 21), null, null, null, null, null, null, null,
                null, null, null, null, null, true, null),
            new Sender(h), CancellationToken.None);

        var problem = Assert.IsType<ProblemHttpResult>(result);
        Assert.Equal(StatusCodes.Status409Conflict, problem.StatusCode);
        Assert.Equal("tournaments.plan_month_limit", problem.ProblemDetails.Extensions["code"]);
        Assert.Equal("tournaments.errors.plan_month_limit", problem.ProblemDetails.Detail);
        Assert.Empty(h.Tournaments.Added);
    }

    [Fact]
    public async Task Endpoint_Update_Uncancel_Returns409()
    {
        var (h, org) = await TenantAsync();
        h.Tournaments.Seed(org, "June Open", startDate: new(2026, 6, 1), endDate: new(2026, 6, 2));
        var c = h.Tournaments.Seed(org, "Cancelled", startDate: new(2026, 6, 10), endDate: new(2026, 6, 11), status: "cancelled");

        var result = await AdminTournamentsEndpointsExtensions.UpdateAsync(
            c.Id,
            new UpdateTournamentRequest("Renamed", null, null, Guid.NewGuid(), null, null, null, null, null, "registration_open",
                new DateOnly(2026, 6, 10), new DateOnly(2026, 6, 11), null, null, null, null, null, null, null,
                null, null, null, null, null, true, null),
            new Sender(h), CancellationToken.None);

        var problem = Assert.IsType<ProblemHttpResult>(result);
        Assert.Equal(StatusCodes.Status409Conflict, problem.StatusCode);
        Assert.Equal("tournaments.plan_month_limit", problem.ProblemDetails.Extensions["code"]);
        Assert.Empty(h.Tournaments.Updated);
    }

    [Theory]
    [InlineData(2026, 12, 28, 2027, 1, 2, false)]  // spans year end into occupied Jan 2027
    [InlineData(2027, 1, 31, 2027, 1, 31, false)]  // last day of the occupied month
    [InlineData(2026, 12, 1, 2026, 12, 31, true)]  // previous month, other year boundary side
    [InlineData(2027, 2, 1, 2027, 2, 1, true)]     // next month
    [InlineData(2026, 1, 10, 2026, 1, 12, true)]   // same month number, other year
    [InlineData(2028, 1, 10, 2028, 1, 12, true)]   // same month number, other year
    [InlineData(2026, 11, 30, 2027, 3, 1, false)]  // spans over the occupied month
    public async Task Create_MonthAndYearBoundaries(int y1, int m1, int d1, int y2, int m2, int d2, bool allowed)
    {
        var (h, org) = await TenantAsync();
        h.Tournaments.Seed(org, "Jan 2027", startDate: new(2027, 1, 1), endDate: new(2027, 1, 1));

        var result = await h.Create.Handle(
            CreateCommand(org) with { StartDate = new(y1, m1, d1), EndDate = new(y2, m2, d2) }, CancellationToken.None);

        Assert.Equal(allowed, result.IsSuccess);
        if (!allowed) Assert.Equal(AdminTournamentErrors.PlanMonthLimit, result.Error);
    }

    [Fact]
    public async Task Create_ExistingMultiMonthTournamentOccupiesItsMiddleMonth()
    {
        var (h, org) = await TenantAsync();
        h.Tournaments.Seed(org, "Long", startDate: new(2026, 5, 25), endDate: new(2026, 7, 5));

        var result = await h.Create.Handle(
            CreateCommand(org) with { StartDate = new(2026, 6, 10), EndDate = new(2026, 6, 11) }, CancellationToken.None);

        Assert.Equal(AdminTournamentErrors.PlanMonthLimit, result.Error);
    }

    [Theory]
    [InlineData(UserRole.Admin)]
    [InlineData(UserRole.Editor)]
    [InlineData(UserRole.User)]
    public async Task NonSystemAdminRoles_AreNotExempt(UserRole role)
    {
        var (h, org) = await TenantAsync(role);
        h.Tournaments.Seed(org, "June Open", startDate: new(2026, 6, 1), endDate: new(2026, 6, 2));

        var result = await h.Create.Handle(
            CreateCommand(org) with { StartDate = new(2026, 6, 20), EndDate = new(2026, 6, 21) }, CancellationToken.None);

        Assert.False(result.IsSuccess);
        // Either refused by access (role-dependent) or by the plan; never accepted.
        Assert.Empty(h.Tournaments.Added);
    }

    [Fact]
    public async Task Update_CancelledStaysCancelled_NoDateChange_InOccupiedMonth_Succeeds()
    {
        var (h, org) = await TenantAsync();
        h.Tournaments.Seed(org, "June Open", startDate: new(2026, 6, 1), endDate: new(2026, 6, 2));
        var c = h.Tournaments.Seed(org, "Cancelled", startDate: new(2026, 6, 10), endDate: new(2026, 6, 11), status: "cancelled");

        var result = await h.Update.Handle(
            UpdateCommand(c.Id) with { StartDate = new(2026, 6, 10), EndDate = new(2026, 6, 11), Status = "cancelled" },
            CancellationToken.None);

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task Update_StatusChangeOnly_ExistingOverlap_Succeeds()
    {
        var (h, org) = await TenantAsync();
        h.Tournaments.Seed(org, "June Open", startDate: new(2026, 6, 1), endDate: new(2026, 6, 2), status: "in_progress");
        var b = h.Tournaments.Seed(org, "June Cup", startDate: new(2026, 6, 10), endDate: new(2026, 6, 11), status: "registration_open");

        var result = await h.Update.Handle(
            UpdateCommand(b.Id) with { StartDate = new(2026, 6, 10), EndDate = new(2026, 6, 11), Status = "finished" },
            CancellationToken.None);

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task Update_ExtendingEndIntoOccupiedMonth_IsRefused()
    {
        var (h, org) = await TenantAsync();
        h.Tournaments.Seed(org, "July Open", startDate: new(2026, 7, 10), endDate: new(2026, 7, 11));
        var june = h.Tournaments.Seed(org, "June", startDate: new(2026, 6, 28), endDate: new(2026, 6, 29));

        var result = await h.Update.Handle(
            UpdateCommand(june.Id) with { StartDate = new(2026, 6, 28), EndDate = new(2026, 7, 1) }, CancellationToken.None);

        Assert.Equal(AdminTournamentErrors.PlanMonthLimit, result.Error);
        Assert.Empty(h.Tournaments.Updated);
    }

    [Fact]
    public async Task Cancelled_StatusCasing_DoesNotCount_AndCancelledCreateWithCasing_Allowed()
    {
        var (h, org) = await TenantAsync();
        h.Tournaments.Seed(org, "Old", startDate: new(2026, 6, 1), endDate: new(2026, 6, 2), status: "Cancelled");

        var first = await h.Create.Handle(
            CreateCommand(org) with { StartDate = new(2026, 6, 20), EndDate = new(2026, 6, 21) }, CancellationToken.None);
        var second = await h.Create.Handle(
            CreateCommand(org) with { StartDate = new(2026, 6, 22), EndDate = new(2026, 6, 23), Status = " CANCELLED " }, CancellationToken.None);

        Assert.True(first.IsSuccess);
        Assert.True(second.IsSuccess);
    }

    [Fact]
    public async Task Update_SystemAdmin_UncancelIntoOccupiedMonth_IsExempt()
    {
        var h = new AdminTournamentsListTestHarness(Now);
        var org = (await h.Users.SeedOrganizationAsync(Guid.NewGuid(), "Org A")).Id.Value;
        h.Tournaments.Seed(org, "June Open", startDate: new(2026, 6, 1), endDate: new(2026, 6, 2));
        var c = h.Tournaments.Seed(org, "Cancelled", startDate: new(2026, 6, 10), endDate: new(2026, 6, 11), status: "cancelled");
        await AuthenticateAsync(h, UserRole.SystemAdmin, tenantId: null);

        var result = await h.Update.Handle(
            UpdateCommand(c.Id) with { StartDate = new(2026, 6, 10), EndDate = new(2026, 6, 11), Status = null }, CancellationToken.None);

        Assert.True(result.IsSuccess);
    }

    private sealed class Sender(AdminTournamentsListTestHarness h) : ISender
    {
        public async Task<TResponse> Send<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken = default)
        {
            object result = request switch
            {
                CreateTournamentCommand command => await h.Create.Handle(command, cancellationToken),
                UpdateTournamentCommand command => await h.Update.Handle(command, cancellationToken),
                _ => throw new NotSupportedException(request.GetType().Name),
            };
            return (TResponse)result;
        }

        public Task Send<TRequest>(TRequest request, CancellationToken cancellationToken = default) where TRequest : IRequest =>
            throw new NotSupportedException();

        public Task<object?> Send(object request, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public IAsyncEnumerable<TResponse> CreateStream<TResponse>(IStreamRequest<TResponse> request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public IAsyncEnumerable<object?> CreateStream(object request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }
}

[Collection(PostgreSqlCollection.Name)]
public sealed class PlansMigrationDownTests(PostgreSqlFixture fixture)
{
    private const string PreviousMigration = "20261225075544_AddGoalScoring";

    [Fact]
    public async Task Up_Down_Up_KeepsOrganizations_AndReassignsInitial()
    {
        var connectionString = await fixture.CreateEmptyDatabaseAsync();
        var ids = Enumerable.Range(0, 3).Select(_ => Guid.NewGuid()).ToArray();
        await using (var before = PostgreSqlFixture.CreateContext(connectionString))
        {
            await before.GetService<IMigrator>().MigrateAsync(PreviousMigration);
            foreach (var id in ids)
            {
                await before.Database.ExecuteSqlInterpolatedAsync($"""
                    INSERT INTO organizations (id, tenant_id, display_name, type, is_active, created_by_user_id, created_at_utc, updated_at_utc, public_profile_enabled)
                    VALUES ({id}, {Guid.NewGuid()}, {"Org " + id}, 'club', true, {Guid.NewGuid()}, now(), now(), false);
                    """);
            }
        }

        await using (var up = PostgreSqlFixture.CreateContext(connectionString))
        {
            await up.Database.MigrateAsync();
            Assert.Equal(3, await up.Organizations.CountAsync(o => o.PlanId == Plan.InitialId.Value));
            await up.GetService<IMigrator>().MigrateAsync(PreviousMigration);
        }

        await using (var down = PostgreSqlFixture.CreateContext(connectionString))
        {
            var count = await down.Database.SqlQueryRaw<int>("SELECT count(*)::int AS \"Value\" FROM organizations").SingleAsync();
            Assert.Equal(3, count);
            var plansTable = await down.Database.SqlQueryRaw<int>("SELECT count(*)::int AS \"Value\" FROM information_schema.tables WHERE table_name = 'plans'").SingleAsync();
            Assert.Equal(0, plansTable);
            var planColumn = await down.Database.SqlQueryRaw<int>("SELECT count(*)::int AS \"Value\" FROM information_schema.columns WHERE table_name = 'organizations' AND column_name = 'plan_id'").SingleAsync();
            Assert.Equal(0, planColumn);
            await down.Database.MigrateAsync();
            Assert.Equal(3, await down.Organizations.CountAsync(o => o.PlanId == Plan.InitialId.Value));
            Assert.Equal(1, await down.Plans.CountAsync());
        }
    }
}
