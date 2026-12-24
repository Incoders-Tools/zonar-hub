using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using ZonarHub.ApiService.Endpoints.Admin.Circuit.Teams;
using ZonarHub.Application.Common.Pagination;
using ZonarHub.Application.Features.AdminTournaments;
using ZonarHub.Application.Features.Teams;
using ZonarHub.Domain.Players;
using ZonarHub.Domain.Registrations;
using ZonarHub.Domain.Teams;
using ZonarHub.Tests.Application.Registrations;
using static ZonarHub.Tests.Api.Registrations.AdminPlayersEndpointTests;
using static ZonarHub.Tests.Application.Registrations.RegistrationsTestHarness;
using Endpoints = ZonarHub.ApiService.Endpoints.Admin.Circuit.Teams.AdminTeamsEndpointsExtensions;

namespace ZonarHub.Tests.Api.Teams;

/// <summary>
/// Teams of an organization (S1, S3 of teams) through the real handlers: tenant rule, list filters, create and update with
/// members and captain, the unique name per organization and sport, delete while in use, approve and reject.
/// </summary>
public class AdminTeamsEndpointTests
{
    public static TheoryData<string> Operations => new() { "list", "get", "create", "update", "delete", "approve", "reject" };

    [Theory]
    [MemberData(nameof(Operations))]
    public async Task EveryEndpoint_AnotherTenantsOrganization_IsForbiddenWithoutWriting(string operation)
    {
        var h = new RegistrationsTestHarness();
        var org = await h.ForeignOrganizationAsync();
        await h.EnableSportsAsync(org, Futbol);
        var ana = h.SeedPlayer(org, "Ana", "Gil");
        var team = h.SeedTeam(org, "Halcones", [ana], TeamStatus.PendingApproval);

        var result = await InvokeAsync(operation, h, org, team.Id.Value, ana.Id.Value);

        AssertProblem(result, StatusCodes.Status403Forbidden, AdminTournamentErrors.Forbidden.Code);
        Assert.Empty(h.Teams.Writes);
        Assert.Equal(("Halcones", TeamStatus.PendingApproval), (h.Teams.Find(team.Id)!.Name, h.Teams.Find(team.Id)!.Status));
    }

    [Fact]
    public async Task Create_StoresAnActiveTeamWithItsMembersInOrderAndTheCaptain()
    {
        var h = new RegistrationsTestHarness();
        var org = await h.OwnOrganizationAsync();
        await h.EnableSportsAsync(org, Futbol);
        var ana = h.SeedPlayer(org, "Ana", "Gil");
        var bea = h.SeedPlayer(org, "Bea", "Paz", status: PlayerStatus.PendingApproval);

        var result = await Endpoints.CreateAsync(
            org,
            new TeamBody(" Los Halcones ", Futbol, Fourth, " https://img.test/h.png ", " notas ", [bea.Id.Value, ana.Id.Value], ana.Id.Value),
            h.Sender,
            CancellationToken.None);

        var created = Assert.IsType<Created<TeamResponse>>(result);
        var team = created.Value!;
        Assert.Equal($"/api/admin/organizations/{org}/teams/{team.Id}", created.Location);
        Assert.Equal((org, Futbol, "Los Halcones", (Guid?)Fourth), (team.OrganizationId, team.SportId, team.Name, team.CategoryId));
        Assert.Equal(("https://img.test/h.png", "notas", true), (team.LogoUrl, team.Notes, team.IsActive));
        Assert.Equal(("active", (DateTime?)null, (Guid?)ana.Id.Value), (team.Status, team.PendingSince, team.CaptainPlayerId));
        Assert.Equal(
            [new TeamMemberResponse(bea.Id.Value, "Bea Paz", false), new TeamMemberResponse(ana.Id.Value, "Ana Gil", true)],
            team.Members);
        Assert.Equal((Now, Now), (team.CreatedAt, team.UpdatedAt));
        Assert.Equal([$"add:{team.Id}"], h.Teams.Writes);
    }

    [Fact]
    public async Task Create_InvalidInput_IsRefusedWithItsCodeWithoutWriting()
    {
        var h = new RegistrationsTestHarness();
        var org = await h.OwnOrganizationAsync();
        await h.EnableSportsAsync(org, Futbol);
        var ana = h.SeedPlayer(org, "Ana", "Gil");
        var rejected = h.SeedPlayer(org, "Eva", "Rechazada", status: PlayerStatus.Rejected);
        var foreign = h.SeedPlayer(Guid.NewGuid(), "Fer", "Ajeno");

        async Task AssertRefused(TeamBody body, int status, string code) =>
            AssertProblem(await Endpoints.CreateAsync(org, body, h.Sender, CancellationToken.None), status, code);

        await AssertRefused(new TeamBody(" ", Futbol, MemberPlayerIds: [ana.Id.Value]), StatusCodes.Status400BadRequest, "teams.name_required");
        await AssertRefused(new TeamBody("Halcones", Rugby, MemberPlayerIds: [ana.Id.Value]), StatusCodes.Status400BadRequest, "teams.sport_not_enabled");
        await AssertRefused(new TeamBody("Halcones", Futbol, Guid.NewGuid(), MemberPlayerIds: [ana.Id.Value]), StatusCodes.Status400BadRequest, "teams.unknown_category");
        await AssertRefused(new TeamBody("Halcones", Futbol, MemberPlayerIds: [Guid.NewGuid()]), StatusCodes.Status400BadRequest, "teams.invalid_member");
        await AssertRefused(new TeamBody("Halcones", Futbol, MemberPlayerIds: [rejected.Id.Value]), StatusCodes.Status400BadRequest, "teams.invalid_member");
        await AssertRefused(new TeamBody("Halcones", Futbol, MemberPlayerIds: [foreign.Id.Value]), StatusCodes.Status400BadRequest, "teams.invalid_member");
        await AssertRefused(new TeamBody("Halcones", Futbol, MemberPlayerIds: [ana.Id.Value], CaptainPlayerId: rejected.Id.Value), StatusCodes.Status400BadRequest, "teams.invalid_captain");
        Assert.Empty(h.Teams.Writes);
    }

    [Fact]
    public async Task Create_NameIsUniquePerOrganizationAndSportIgnoringCase()
    {
        var h = new RegistrationsTestHarness();
        var org = await h.OwnOrganizationAsync();
        await h.EnableSportsAsync(org, Futbol, Rugby);
        h.SeedTeam(org, "Los Halcones", []);

        var taken = await Endpoints.CreateAsync(org, new TeamBody("  LOS halcones ", Futbol, MemberPlayerIds: []), h.Sender, CancellationToken.None);
        var otherSport = await Endpoints.CreateAsync(org, new TeamBody("Los Halcones", Rugby, MemberPlayerIds: []), h.Sender, CancellationToken.None);

        AssertProblem(taken, StatusCodes.Status409Conflict, "teams.name_taken");
        Assert.IsType<Created<TeamResponse>>(otherSport);
        Assert.Single(h.Teams.Writes);
    }

    [Fact]
    public async Task List_FiltersBySportStatusAndName_PagesByName_AndByDefaultLeavesOutRejectedTeams()
    {
        var h = new RegistrationsTestHarness();
        var org = await h.OwnOrganizationAsync();
        var ana = h.SeedPlayer(org, "Ana", "Gil");
        h.SeedTeam(org, "Cóndores", [ana]);
        h.SeedTeam(org, "Águilas", [], TeamStatus.PendingApproval);
        h.SeedTeam(org, "Búhos", [], TeamStatus.Rejected);
        h.SeedTeam(org, "Albatros", [], sportId: Rugby);
        h.SeedTeam(Guid.NewGuid(), "Ajenos", []);

        var all = Page(await Endpoints.ListAsync(org, null, null, null, null, null, h.Sender, CancellationToken.None));
        var futbol = Page(await Endpoints.ListAsync(org, Futbol, null, null, null, null, h.Sender, CancellationToken.None));
        var rejected = Page(await Endpoints.ListAsync(org, null, "rejected", null, null, null, h.Sender, CancellationToken.None));
        var search = Page(await Endpoints.ListAsync(org, null, null, "cÓn", null, null, h.Sender, CancellationToken.None));
        var paged = Page(await Endpoints.ListAsync(org, null, null, null, 2, 1, h.Sender, CancellationToken.None));

        Assert.Equal(["Albatros", "Cóndores", "Águilas"], all.Items.Select(t => t.Name));
        Assert.Equal(["Cóndores", "Águilas"], futbol.Items.Select(t => t.Name));
        Assert.Equal(["Búhos"], rejected.Items.Select(t => t.Name));
        Assert.Equal(["Cóndores"], search.Items.Select(t => t.Name));
        Assert.Equal([new TeamMemberResponse(ana.Id.Value, "Ana Gil", false)], search.Items[0].Members);
        Assert.Equal(["Cóndores"], paged.Items.Select(t => t.Name));
        Assert.Equal((2, 1, 3), (paged.Page, paged.PageSize, paged.TotalCount));
    }

    [Theory]
    [InlineData("pending")]
    [InlineData("Active")]
    public async Task List_UnknownStatus_IsBadRequest(string status)
    {
        var h = new RegistrationsTestHarness();
        var org = await h.OwnOrganizationAsync();

        AssertProblem(
            await Endpoints.ListAsync(org, null, status, null, null, null, h.Sender, CancellationToken.None),
            StatusCodes.Status400BadRequest,
            "teams.invalid_status");
    }

    [Fact]
    public async Task Get_ReturnsTheTeam_AndAnUnknownOrForeignTeamIsNotFound()
    {
        var h = new RegistrationsTestHarness();
        var org = await h.OwnOrganizationAsync();
        var ana = h.SeedPlayer(org, "Ana", "Gil");
        var team = h.SeedTeam(org, "Halcones", [ana], TeamStatus.PendingApproval, captain: ana);
        var foreign = h.SeedTeam(Guid.NewGuid(), "Ajenos", []);

        var found = Assert.IsType<Ok<TeamResponse>>(await Endpoints.GetAsync(org, team.Id.Value, h.Sender, CancellationToken.None)).Value!;

        Assert.Equal(("Halcones", "pending_approval", (DateTime?)Now.AddDays(-1), (Guid?)ana.Id.Value), (found.Name, found.Status, found.PendingSince, found.CaptainPlayerId));
        foreach (var id in new[] { Guid.NewGuid(), foreign.Id.Value })
            AssertProblem(await Endpoints.GetAsync(org, id, h.Sender, CancellationToken.None), StatusCodes.Status404NotFound, "teams.not_found");
    }

    [Fact]
    public async Task Update_ReplacesTheBodyAndActivity_KeepsTheStatus_AndRefusesATakenNameOrUnknownTeam()
    {
        var h = new RegistrationsTestHarness();
        var org = await h.OwnOrganizationAsync();
        await h.EnableSportsAsync(org, Futbol);
        var ana = h.SeedPlayer(org, "Ana", "Gil");
        var bea = h.SeedPlayer(org, "Bea", "Paz");
        var team = h.SeedTeam(org, "Halcones", [ana], TeamStatus.PendingApproval);
        h.SeedTeam(org, "Águilas", []);
        h.Tournaments.Users.Clock.UtcNow = Now.AddHours(1);

        var updated = Assert.IsType<Ok<TeamResponse>>(await Endpoints.UpdateAsync(
            org, team.Id.Value, new TeamBody("Halcones B", Futbol, null, null, null, [ana.Id.Value, bea.Id.Value], bea.Id.Value, false), h.Sender, CancellationToken.None)).Value!;
        var taken = await Endpoints.UpdateAsync(org, team.Id.Value, new TeamBody("águilas", Futbol, MemberPlayerIds: []), h.Sender, CancellationToken.None);
        var unknown = await Endpoints.UpdateAsync(org, Guid.NewGuid(), new TeamBody("Otro", Futbol, MemberPlayerIds: []), h.Sender, CancellationToken.None);

        Assert.Equal(("Halcones B", false, "pending_approval", Now.AddHours(1)), (updated.Name, updated.IsActive, updated.Status, updated.UpdatedAt));
        Assert.Equal([ana.Id.Value, bea.Id.Value], updated.Members.Select(m => m.PlayerId));
        Assert.Equal((Guid?)bea.Id.Value, updated.CaptainPlayerId);
        AssertProblem(taken, StatusCodes.Status409Conflict, "teams.name_taken");
        AssertProblem(unknown, StatusCodes.Status404NotFound, "teams.not_found");
        Assert.Equal([$"update:{team.Id}"], h.Teams.Writes);
        Assert.Equal("Halcones B", h.Teams.Find(team.Id)!.Name);
    }

    [Theory]
    [InlineData(RegistrationStatus.Pending)]
    [InlineData(RegistrationStatus.Confirmed)]
    [InlineData(RegistrationStatus.Waitlisted)]
    public async Task Delete_TeamWithAnActiveRegistration_IsInUse(RegistrationStatus status)
    {
        var h = new RegistrationsTestHarness();
        var org = await h.OwnOrganizationAsync();
        var team = h.SeedTeam(org, "Halcones", h.SeedPlayers(org, "Jugador", 2));
        h.SeedTeamRegistration(await h.TeamsTournamentAsync(org), status, team);

        AssertProblem(await Endpoints.DeleteAsync(org, team.Id.Value, h.Sender, CancellationToken.None), StatusCodes.Status409Conflict, "teams.in_use");
        Assert.NotNull(h.Teams.Find(team.Id));
    }

    [Fact]
    public async Task Delete_TeamWithOnlyClosedRegistrations_IsNoContent_AndAnUnknownTeamIsNotFound()
    {
        var h = new RegistrationsTestHarness();
        var org = await h.OwnOrganizationAsync();
        var team = h.SeedTeam(org, "Halcones", h.SeedPlayers(org, "Jugador", 2));
        h.SeedTeamRegistration(await h.TeamsTournamentAsync(org), RegistrationStatus.Cancelled, team);

        Assert.IsType<NoContent>(await Endpoints.DeleteAsync(org, team.Id.Value, h.Sender, CancellationToken.None));
        Assert.Null(h.Teams.Find(team.Id));
        AssertProblem(await Endpoints.DeleteAsync(org, team.Id.Value, h.Sender, CancellationToken.None), StatusCodes.Status404NotFound, "teams.not_found");
    }

    [Theory]
    [InlineData(TeamStatus.PendingApproval)]
    [InlineData(TeamStatus.Rejected)]
    public async Task Approve_PendingOrRejectedTeam_BecomesActive(TeamStatus from)
    {
        var h = new RegistrationsTestHarness();
        var org = await h.OwnOrganizationAsync();
        var team = h.SeedTeam(org, "Halcones", [], from);
        h.Tournaments.Users.Clock.UtcNow = Now.AddHours(1);

        Assert.IsType<NoContent>(await Endpoints.ApproveAsync(org, team.Id.Value, h.Sender, CancellationToken.None));

        var stored = h.Teams.Find(team.Id)!;
        Assert.Equal((TeamStatus.Active, (DateTime?)null, Now.AddHours(1)), (stored.Status, stored.PendingSinceUtc, stored.UpdatedAtUtc));
        Assert.Equal([$"status:{team.Id}"], h.Teams.Writes);
    }

    [Fact]
    public async Task Approve_ActiveTeam_IsNoContentWithoutWriting_AndAnUnknownTeamIsNotFound()
    {
        var h = new RegistrationsTestHarness();
        var org = await h.OwnOrganizationAsync();
        var team = h.SeedTeam(org, "Halcones", []);

        Assert.IsType<NoContent>(await Endpoints.ApproveAsync(org, team.Id.Value, h.Sender, CancellationToken.None));
        AssertProblem(await Endpoints.ApproveAsync(org, Guid.NewGuid(), h.Sender, CancellationToken.None), StatusCodes.Status404NotFound, "teams.not_found");
        AssertProblem(await Endpoints.RejectAsync(org, Guid.NewGuid(), h.Sender, CancellationToken.None), StatusCodes.Status404NotFound, "teams.not_found");
        Assert.Empty(h.Teams.Writes);
    }

    [Fact]
    public async Task Reject_PendingTeam_CancelsItsPendingAndWaitlistedRegistrations_AndBecomesRejected()
    {
        var h = new RegistrationsTestHarness();
        var org = await h.OwnOrganizationAsync();
        var team = h.SeedTeam(org, "Halcones", h.SeedPlayers(org, "Jugador", 2), TeamStatus.PendingApproval);
        var pending = h.SeedTeamRegistration(await h.TeamsTournamentAsync(org), RegistrationStatus.Pending, team);
        var waitlisted = h.SeedTeamRegistration(await h.TeamsTournamentAsync(org), RegistrationStatus.Waitlisted, team);
        var other = h.SeedTeam(org, "Otros", h.SeedPlayers(org, "Otro", 2), TeamStatus.PendingApproval);
        var untouched = h.SeedTeamRegistration(await h.TeamsTournamentAsync(org), RegistrationStatus.Pending, other);

        Assert.IsType<NoContent>(await Endpoints.RejectAsync(org, team.Id.Value, h.Sender, CancellationToken.None));

        Assert.Equal(TeamStatus.Rejected, h.Teams.Find(team.Id)!.Status);
        Assert.Equal(RegistrationStatus.Cancelled, h.Registrations.Find(pending.Registration.Id.Value)!.Status);
        Assert.Equal(RegistrationStatus.Cancelled, h.Registrations.Find(waitlisted.Registration.Id.Value)!.Status);
        Assert.Equal(RegistrationStatus.Pending, h.Registrations.Find(untouched.Registration.Id.Value)!.Status);
        Assert.Equal(["status:Cancelled", "status:Cancelled"], h.Registrations.Writes);
    }

    [Fact]
    public async Task Reject_ActiveTeam_IsAnInvalidTransitionWithoutWriting_AndARejectedTeamIsLeftAsItIs()
    {
        var h = new RegistrationsTestHarness();
        var org = await h.OwnOrganizationAsync();
        var active = h.SeedTeam(org, "Halcones", []);
        var rejected = h.SeedTeam(org, "Búhos", [], TeamStatus.Rejected);

        AssertProblem(await Endpoints.RejectAsync(org, active.Id.Value, h.Sender, CancellationToken.None), StatusCodes.Status409Conflict, "teams.invalid_status_transition");
        Assert.IsType<NoContent>(await Endpoints.RejectAsync(org, rejected.Id.Value, h.Sender, CancellationToken.None));
        Assert.Empty(h.Teams.Writes);
    }

    [Fact]
    public void TeamEndpoints_RequireAdminOrAbove_AndAreDocumented()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Services.AddSingleton(new RegistrationsTestHarness().Sender);
        var app = builder.Build();
        app.MapAdminTeamsEndpoints();
        var endpoints = ((IEndpointRouteBuilder)app).DataSources.SelectMany(s => s.Endpoints).OfType<RouteEndpoint>().ToList();

        const string Prefix = "/api/admin/organizations/{organizationId:guid}/teams";
        Assert.Equal(
            [$"DELETE {Prefix}/{{id:guid}}", $"GET {Prefix}/", $"GET {Prefix}/{{id:guid}}", $"POST {Prefix}/", $"POST {Prefix}/{{id:guid}}/approve", $"POST {Prefix}/{{id:guid}}/reject", $"PUT {Prefix}/{{id:guid}}"],
            endpoints.Select(e => $"{e.Metadata.GetMetadata<HttpMethodMetadata>()!.HttpMethods.Single()} {e.RoutePattern.RawText}").Order(StringComparer.Ordinal));
        foreach (var endpoint in endpoints)
        {
            Assert.Contains(endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>(), a => a.Policy == "AdminOrAbove");
            Assert.False(string.IsNullOrWhiteSpace(endpoint.Metadata.GetMetadata<IEndpointSummaryMetadata>()?.Summary));
            Assert.False(string.IsNullOrWhiteSpace(endpoint.Metadata.GetMetadata<IEndpointDescriptionMetadata>()?.Description));
            Assert.Contains(endpoint.Metadata.GetOrderedMetadata<IProducesResponseTypeMetadata>(), p => p.StatusCode == StatusCodes.Status403Forbidden);
        }
    }

    private static PageResult<TeamResponse> Page(IResult result) => Assert.IsType<Ok<PageResult<TeamResponse>>>(result).Value!;

    private static Task<IResult> InvokeAsync(string operation, RegistrationsTestHarness h, Guid org, Guid teamId, Guid playerId) => operation switch
    {
        "list" => Endpoints.ListAsync(org, null, null, null, null, null, h.Sender, CancellationToken.None),
        "get" => Endpoints.GetAsync(org, teamId, h.Sender, CancellationToken.None),
        "create" => Endpoints.CreateAsync(org, new TeamBody("Nuevo", Futbol, MemberPlayerIds: [playerId]), h.Sender, CancellationToken.None),
        "update" => Endpoints.UpdateAsync(org, teamId, new TeamBody("Otro", Futbol, MemberPlayerIds: [playerId]), h.Sender, CancellationToken.None),
        "delete" => Endpoints.DeleteAsync(org, teamId, h.Sender, CancellationToken.None),
        "approve" => Endpoints.ApproveAsync(org, teamId, h.Sender, CancellationToken.None),
        _ => Endpoints.RejectAsync(org, teamId, h.Sender, CancellationToken.None),
    };
}
