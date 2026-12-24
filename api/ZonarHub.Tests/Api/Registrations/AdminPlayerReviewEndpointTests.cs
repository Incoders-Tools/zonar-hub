using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using ZonarHub.ApiService.Endpoints.Admin.Circuit.Players;
using ZonarHub.Application.Common.Pagination;
using ZonarHub.Application.Features.Players;
using ZonarHub.Application.Features.TournamentRegistrations;
using ZonarHub.Domain.Players;
using ZonarHub.Domain.Registrations;
using ZonarHub.Tests.Application.Registrations;
using static ZonarHub.Tests.Api.Registrations.AdminPlayersEndpointTests;
using static ZonarHub.Tests.Application.Registrations.RegistrationsTestHarness;
using RegistrationEndpoints = ZonarHub.ApiService.Endpoints.Admin.Circuit.Tournaments.AdminTournamentRegistrationsEndpointsExtensions;

namespace ZonarHub.Tests.Api.Registrations;

/// <summary>
/// Players pending approval (S2 of registration-experience): their status in the admin API, the status filter, approve
/// and reject, the cancellation of a rejected player's open registrations, and the approval a confirmation implies.
/// </summary>
public class AdminPlayerReviewEndpointTests
{
    [Fact]
    public async Task List_ShowsTheStatus_AndByDefaultLeavesOutRejectedPlayers()
    {
        var h = new RegistrationsTestHarness();
        var org = await h.OwnOrganizationAsync();
        h.SeedPlayer(org, "Ana", "Activa");
        h.SeedPlayer(org, "Bea", "Pendiente", status: PlayerStatus.PendingApproval);
        h.SeedPlayer(org, "Eva", "Rechazada", status: PlayerStatus.Rejected);

        var all = Page(await AdminPlayersEndpointsExtensions.ListAsync(org, null, null, null, null, null, h.Sender, CancellationToken.None));

        Assert.Equal(
            [("Activa", "active", (DateTime?)null), ("Pendiente", "pending_approval", Now.AddDays(-1))],
            all.Items.Select(p => (p.LastName, p.Status, p.PendingSince)));
        Assert.Equal(2, all.TotalCount);
    }

    [Theory]
    [InlineData("active", "Activa")]
    [InlineData("pending_approval", "Pendiente")]
    [InlineData("rejected", "Rechazada")]
    public async Task List_StatusFilter_ReturnsOnlyThatStatus(string status, string lastName)
    {
        var h = new RegistrationsTestHarness();
        var org = await h.OwnOrganizationAsync();
        h.SeedPlayer(org, "Ana", "Activa");
        h.SeedPlayer(org, "Bea", "Pendiente", status: PlayerStatus.PendingApproval);
        h.SeedPlayer(org, "Eva", "Rechazada", status: PlayerStatus.Rejected);

        var page = Page(await AdminPlayersEndpointsExtensions.ListAsync(org, null, null, status, null, null, h.Sender, CancellationToken.None));

        Assert.Equal([lastName], page.Items.Select(p => p.LastName));
    }

    [Theory]
    [InlineData("pending")]
    [InlineData("Active")]
    [InlineData("all")]
    public async Task List_UnknownStatus_IsBadRequest(string status)
    {
        var h = new RegistrationsTestHarness();
        var org = await h.OwnOrganizationAsync();

        var result = await AdminPlayersEndpointsExtensions.ListAsync(org, null, null, status, null, null, h.Sender, CancellationToken.None);

        AssertProblem(result, StatusCodes.Status400BadRequest, "players.invalid_status");
    }

    [Theory]
    [InlineData(PlayerStatus.PendingApproval)]
    [InlineData(PlayerStatus.Rejected)]
    public async Task Approve_PendingOrRejectedPlayer_BecomesActive(PlayerStatus from)
    {
        var h = new RegistrationsTestHarness();
        var org = await h.OwnOrganizationAsync();
        var player = h.SeedPlayer(org, "Bea", "Paz", status: from);
        h.Tournaments.Users.Clock.UtcNow = Now.AddHours(1);

        var result = await AdminPlayersEndpointsExtensions.ApproveAsync(org, player.Id.Value, h.Sender, CancellationToken.None);

        Assert.IsType<NoContent>(result);
        var stored = h.Players.Find(player.Id)!;
        Assert.Equal((PlayerStatus.Active, (DateTime?)null, Now.AddHours(1)), (stored.Status, stored.PendingSinceUtc, stored.UpdatedAtUtc));
        Assert.Equal([$"status:{player.Id}"], h.Players.Writes);
        var listed = Assert.IsType<Ok<PlayerResponse>>(
            await AdminPlayersEndpointsExtensions.GetAsync(org, player.Id.Value, h.Sender, CancellationToken.None)).Value!;
        Assert.Equal(("active", (DateTime?)null), (listed.Status, listed.PendingSince));
    }

    [Fact]
    public async Task Approve_ActivePlayer_IsNoContentWithoutWriting()
    {
        var h = new RegistrationsTestHarness();
        var org = await h.OwnOrganizationAsync();
        var player = h.SeedPlayer(org, "Ana", "Gil");

        Assert.IsType<NoContent>(await AdminPlayersEndpointsExtensions.ApproveAsync(org, player.Id.Value, h.Sender, CancellationToken.None));
        Assert.Empty(h.Players.Writes);
    }

    [Theory]
    [InlineData("approve")]
    [InlineData("reject")]
    public async Task ApproveOrReject_UnknownOrForeignPlayer_IsNotFoundWithoutWriting(string operation)
    {
        var h = new RegistrationsTestHarness();
        var org = await h.OwnOrganizationAsync();
        var foreign = h.SeedPlayer(Guid.NewGuid(), "Ana", "Gil", status: PlayerStatus.PendingApproval);

        foreach (var id in new[] { Guid.NewGuid(), foreign.Id.Value })
        {
            var result = operation == "approve"
                ? await AdminPlayersEndpointsExtensions.ApproveAsync(org, id, h.Sender, CancellationToken.None)
                : await AdminPlayersEndpointsExtensions.RejectAsync(org, id, h.Sender, CancellationToken.None);

            AssertProblem(result, StatusCodes.Status404NotFound, "players.not_found");
        }

        Assert.Empty(h.Players.Writes);
        Assert.Equal(PlayerStatus.PendingApproval, h.Players.Find(foreign.Id)!.Status);
    }

    [Fact]
    public async Task Reject_PendingPlayer_BecomesRejected_AndCancelsItsOpenRegistrationsOnly()
    {
        var h = new RegistrationsTestHarness();
        var org = await h.OwnOrganizationAsync();
        var first = await h.TournamentAsync(org);
        var second = await h.TournamentAsync(org);
        var bea = h.SeedPlayer(org, "Bea", "Paz", status: PlayerStatus.PendingApproval);
        var pending = h.SeedRegistration(first, RegistrationStatus.Pending, bea, h.SeedPlayer(org, "Ana", "Gil"));
        var waitlisted = h.SeedRegistration(second, RegistrationStatus.Waitlisted, bea, h.SeedPlayer(org, "Eva", "Sol"));
        var rejected = h.SeedRegistration(second, RegistrationStatus.Rejected, bea, h.SeedPlayer(org, "Flor", "Luz"));
        var others = h.SeedRegistration(first, RegistrationStatus.Pending);

        var result = await AdminPlayersEndpointsExtensions.RejectAsync(org, bea.Id.Value, h.Sender, CancellationToken.None);

        Assert.IsType<NoContent>(result);
        Assert.Equal((PlayerStatus.Rejected, (DateTime?)null), (h.Players.Find(bea.Id)!.Status, h.Players.Find(bea.Id)!.PendingSinceUtc));
        Assert.Equal(
            [RegistrationStatus.Cancelled, RegistrationStatus.Cancelled, RegistrationStatus.Rejected, RegistrationStatus.Pending],
            new[] { pending, waitlisted, rejected, others }.Select(r => h.Registrations.Find(r.Registration.Id.Value)!.Status));
        Assert.Equal(["status:Cancelled", "status:Cancelled"], h.Registrations.Writes);
        Assert.Equal([$"status:{bea.Id}"], h.Players.Writes);
    }

    [Theory]
    [InlineData(null, RegistrationStatus.Cancelled)]
    [InlineData(RegistrationStatus.Waitlisted, RegistrationStatus.Cancelled)]
    [InlineData(RegistrationStatus.Confirmed, RegistrationStatus.Confirmed)]
    public async Task Reject_RegistrationChangedMeanwhile_IsReadAgain_AndCancelledWhileStillOpen(RegistrationStatus? concurrent, RegistrationStatus final)
    {
        var h = new RegistrationsTestHarness();
        var org = await h.OwnOrganizationAsync();
        var tournament = await h.TournamentAsync(org);
        var bea = h.SeedPlayer(org, "Bea", "Paz", status: PlayerStatus.PendingApproval);
        var registration = h.SeedRegistration(tournament, RegistrationStatus.Pending, bea, h.SeedPlayer(org, "Ana", "Gil"));
        var id = registration.Registration.Id.Value;
        h.Registrations.BeforeNextWrite = () => h.Registrations.SeedChange(id, concurrent, RegistrationPaymentStatus.Paid);

        var result = await AdminPlayersEndpointsExtensions.RejectAsync(org, bea.Id.Value, h.Sender, CancellationToken.None);

        Assert.IsType<NoContent>(result);
        Assert.Equal(final, h.Registrations.Find(id)!.Status);
        Assert.Equal(PlayerStatus.Rejected, h.Players.Find(bea.Id)!.Status);
    }

    [Fact]
    public async Task Reject_RegistrationThatKeepsChanging_IsAConflict_AndThePlayerStaysPending()
    {
        var h = new RegistrationsTestHarness();
        var org = await h.OwnOrganizationAsync();
        var tournament = await h.TournamentAsync(org);
        var bea = h.SeedPlayer(org, "Bea", "Paz", status: PlayerStatus.PendingApproval);
        var registration = h.SeedRegistration(tournament, RegistrationStatus.Pending, bea, h.SeedPlayer(org, "Ana", "Gil"));
        var id = registration.Registration.Id.Value;
        h.Registrations.BeforeNextWrite = () =>
        {
            h.Registrations.SeedChange(id, payment: RegistrationPaymentStatus.Paid);
            h.Registrations.BeforeNextWrite = () => h.Registrations.SeedChange(id, payment: RegistrationPaymentStatus.Refunded);
        };

        var result = await AdminPlayersEndpointsExtensions.RejectAsync(org, bea.Id.Value, h.Sender, CancellationToken.None);

        AssertProblem(result, StatusCodes.Status409Conflict, "registrations.concurrent_modification");
        Assert.Equal(RegistrationStatus.Pending, h.Registrations.Find(id)!.Status);
        Assert.Equal(PlayerStatus.PendingApproval, h.Players.Find(bea.Id)!.Status);
        Assert.Empty(h.Players.Writes);
    }

    [Fact]
    public async Task Reject_RejectedPlayer_IsNoContentWithoutWriting()
    {
        var h = new RegistrationsTestHarness();
        var org = await h.OwnOrganizationAsync();
        var bea = h.SeedPlayer(org, "Bea", "Paz", status: PlayerStatus.Rejected);

        Assert.IsType<NoContent>(await AdminPlayersEndpointsExtensions.RejectAsync(org, bea.Id.Value, h.Sender, CancellationToken.None));
        Assert.Empty(h.Players.Writes);
        Assert.Empty(h.Registrations.Writes);
    }

    [Fact]
    public async Task Reject_ActivePlayer_IsConflictWithoutWriting()
    {
        var h = new RegistrationsTestHarness();
        var org = await h.OwnOrganizationAsync();
        var ana = h.SeedPlayer(org, "Ana", "Gil");
        var registration = h.SeedRegistration(await h.TournamentAsync(org), RegistrationStatus.Pending, ana, h.SeedPlayer(org, "Bea", "Paz"));

        var result = await AdminPlayersEndpointsExtensions.RejectAsync(org, ana.Id.Value, h.Sender, CancellationToken.None);

        AssertProblem(result, StatusCodes.Status409Conflict, "players.invalid_status_transition");
        Assert.Empty(h.Players.Writes);
        Assert.Empty(h.Registrations.Writes);
        Assert.Equal(RegistrationStatus.Pending, h.Registrations.Find(registration.Registration.Id.Value)!.Status);
    }

    [Fact]
    public async Task Confirm_ApprovesTheRegistrationsPendingPlayers_AndLeavesTheOthersAsTheyAre()
    {
        var h = new RegistrationsTestHarness();
        var org = await h.OwnOrganizationAsync();
        var tournament = await h.TournamentAsync(org);
        var ana = h.SeedPlayer(org, "Ana", "Gil");
        var bea = h.SeedPlayer(org, "Bea", "Paz", status: PlayerStatus.PendingApproval);
        var registration = h.SeedRegistration(tournament, RegistrationStatus.Pending, ana, bea);

        var confirmed = Assert.IsType<Ok<TournamentRegistrationResponse>>(await RegistrationEndpoints.ConfirmAsync(
            tournament.Id, registration.Registration.Id.Value, new RegistrationRevisionBody(0), h.Sender, CancellationToken.None)).Value!;

        Assert.Equal("confirmed", confirmed.Status);
        Assert.Equal((PlayerStatus.Active, PlayerStatus.Active), (h.Players.Find(ana.Id)!.Status, h.Players.Find(bea.Id)!.Status));
        Assert.Null(h.Players.Find(bea.Id)!.PendingSinceUtc);
        Assert.Equal([$"status:{bea.Id}"], h.Players.Writes);
    }

    [Theory]
    [InlineData("waitlist")]
    [InlineData("reject")]
    public async Task OtherTransitions_KeepThePlayersPending(string operation)
    {
        var h = new RegistrationsTestHarness();
        var org = await h.OwnOrganizationAsync();
        var tournament = await h.TournamentAsync(org);
        var bea = h.SeedPlayer(org, "Bea", "Paz", status: PlayerStatus.PendingApproval);
        var registration = h.SeedRegistration(tournament, RegistrationStatus.Pending, bea, h.SeedPlayer(org, "Ana", "Gil"));
        var id = registration.Registration.Id.Value;

        var result = operation == "waitlist"
            ? await RegistrationEndpoints.WaitlistAsync(tournament.Id, id, new RegistrationRevisionBody(0), h.Sender, CancellationToken.None)
            : await RegistrationEndpoints.RejectAsync(tournament.Id, id, new RegistrationRevisionBody(0), h.Sender, CancellationToken.None);

        Assert.IsType<Ok<TournamentRegistrationResponse>>(result);
        Assert.Equal(PlayerStatus.PendingApproval, h.Players.Find(bea.Id)!.Status);
        Assert.Empty(h.Players.Writes);
    }

    [Theory]
    [InlineData(null, "pending", PlayerStatus.PendingApproval)]
    [InlineData("confirmed", "confirmed", PlayerStatus.Active)]
    public async Task AdminCreate_PendingPlayerCanBePicked_AndACreatedConfirmationApprovesIt(string? requested, string status, PlayerStatus after)
    {
        var h = new RegistrationsTestHarness();
        var org = await h.OwnOrganizationAsync();
        var tournament = await h.TournamentAsync(org);
        var ana = h.SeedPlayer(org, "Ana", "Gil");
        var bea = h.SeedPlayer(org, "Bea", "Paz", status: PlayerStatus.PendingApproval);

        var created = Assert.IsType<Created<TournamentRegistrationResponse>>(await RegistrationEndpoints.CreateAsync(
            tournament.Id, new CreateRegistrationBody([new(1, ana.Id.Value), new(2, bea.Id.Value)], requested), h.Sender, CancellationToken.None)).Value!;

        Assert.Equal(status, created.Status);
        Assert.Equal(after, h.Players.Find(bea.Id)!.Status);
    }

    [Fact]
    public async Task AdminCreate_RejectedPlayer_IsNotFoundWithoutWriting()
    {
        var h = new RegistrationsTestHarness();
        var org = await h.OwnOrganizationAsync();
        var tournament = await h.TournamentAsync(org);
        var ana = h.SeedPlayer(org, "Ana", "Gil");
        var bea = h.SeedPlayer(org, "Bea", "Paz", status: PlayerStatus.Rejected);

        var result = await RegistrationEndpoints.CreateAsync(
            tournament.Id, new CreateRegistrationBody([new(1, ana.Id.Value), new(2, bea.Id.Value)]), h.Sender, CancellationToken.None);

        AssertProblem(result, StatusCodes.Status404NotFound, "registrations.player_not_found");
        Assert.Empty(h.Registrations.Writes);
    }

    [Fact]
    public void ReviewEndpoints_AreMappedForAdmins_AndDocumented()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Services.AddSingleton(new RegistrationsTestHarness().Sender);
        var app = builder.Build();
        app.MapAdminPlayersEndpoints();
        var endpoints = ((IEndpointRouteBuilder)app).DataSources.SelectMany(s => s.Endpoints).OfType<RouteEndpoint>()
            .Where(e => e.RoutePattern.RawText!.EndsWith("/approve", StringComparison.Ordinal) || e.RoutePattern.RawText!.EndsWith("/reject", StringComparison.Ordinal))
            .ToList();

        const string Prefix = "/api/admin/organizations/{organizationId:guid}/players";
        Assert.Equal(
            [$"POST {Prefix}/{{id:guid}}/approve", $"POST {Prefix}/{{id:guid}}/reject"],
            endpoints.Select(e => $"{e.Metadata.GetMetadata<HttpMethodMetadata>()!.HttpMethods.Single()} {e.RoutePattern.RawText}").Order(StringComparer.Ordinal));
        foreach (var endpoint in endpoints)
        {
            Assert.Equal("AdminOrAbove", Assert.Single(endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>()).Policy);
            Assert.False(string.IsNullOrWhiteSpace(endpoint.Metadata.GetMetadata<IEndpointSummaryMetadata>()?.Summary));
            Assert.False(string.IsNullOrWhiteSpace(endpoint.Metadata.GetMetadata<IEndpointDescriptionMetadata>()?.Description));
            Assert.Contains(endpoint.Metadata.GetOrderedMetadata<IProducesResponseTypeMetadata>(), p => p.StatusCode == StatusCodes.Status204NoContent);
        }
    }

    private static PageResult<PlayerResponse> Page(IResult result) => Assert.IsType<Ok<PageResult<PlayerResponse>>>(result).Value!;
}
