using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using ZonarHub.ApiService.Endpoints.Admin.Circuit.Tournaments;
using ZonarHub.Application.Features.AdminTournaments;
using ZonarHub.Application.Features.TournamentDraws;
using ZonarHub.Application.Features.TournamentRegistrations;
using ZonarHub.Domain.Players;
using ZonarHub.Domain.Registrations;
using ZonarHub.Domain.Teams;
using ZonarHub.Tests.Application.Registrations;
using static ZonarHub.Tests.Api.Registrations.AdminPlayersEndpointTests;
using static ZonarHub.Tests.Application.Registrations.RegistrationsTestHarness;
using RegistrationEndpoints = ZonarHub.ApiService.Endpoints.Admin.Circuit.Tournaments.AdminTournamentRegistrationsEndpointsExtensions;

namespace ZonarHub.Tests.Api.Teams;

/// <summary>
/// Team registrations from the backoffice (S1, S3, S4 of teams): a teams tournament registers a team (its members become
/// the participants), within the tournament's team size, with each player in at most one team of the tournament; the draw
/// participants name the team. Other tournaments keep registering players.
/// </summary>
public class AdminTeamRegistrationsEndpointTests
{
    [Fact]
    public async Task Create_TeamOfATeamsTournament_RegistersItsMembersInOrder_AndCarriesTheTeam()
    {
        var h = new RegistrationsTestHarness();
        var org = await h.OwnOrganizationAsync();
        var tournament = await h.TeamsTournamentAsync(org, minMembers: 2, maxMembers: 3);
        var members = h.SeedPlayers(org, "Jugador", 3);
        var team = h.SeedTeam(org, "Halcones", [members[2], members[0], members[1]]);

        var result = await RegistrationEndpoints.CreateAsync(tournament.Id, new CreateRegistrationBody(null, TeamId: team.Id.Value), h.Sender, CancellationToken.None);

        var registration = Assert.IsType<Created<TournamentRegistrationResponse>>(result).Value!;
        Assert.Equal("pending", registration.Status);
        Assert.Equal([(1, members[2].Id.Value), (2, members[0].Id.Value), (3, members[1].Id.Value)], registration.Participants.Select(p => (p.SlotNumber, p.PlayerId)));
        Assert.Equal(new RegistrationTeamResponse(team.Id.Value, "Halcones", 3, "active"), registration.Team);
        Assert.Equal(team.Id, h.Registrations.CreatedRequests.Single().TeamId);
    }

    [Fact]
    public async Task Create_TeamsTournamentWithoutTeam_IsTeamRequired_AndOtherTournamentsRefuseATeam()
    {
        var h = new RegistrationsTestHarness();
        var org = await h.OwnOrganizationAsync();
        var teams = await h.TeamsTournamentAsync(org);
        var doubles = await h.TournamentAsync(org);
        var ana = h.SeedPlayer(org, "Ana", "Gil");
        var bea = h.SeedPlayer(org, "Bea", "Paz");
        var team = h.SeedTeam(org, "Halcones", [ana, bea]);

        var withoutTeam = await RegistrationEndpoints.CreateAsync(teams.Id, new CreateRegistrationBody([new(1, ana.Id.Value), new(2, bea.Id.Value)]), h.Sender, CancellationToken.None);
        var withTeam = await RegistrationEndpoints.CreateAsync(doubles.Id, new CreateRegistrationBody([new(1, ana.Id.Value), new(2, bea.Id.Value)], TeamId: team.Id.Value), h.Sender, CancellationToken.None);

        AssertProblem(withoutTeam, StatusCodes.Status400BadRequest, "registrations.team_required");
        AssertProblem(withTeam, StatusCodes.Status400BadRequest, "registrations.team_not_allowed");
        Assert.Empty(h.Registrations.Writes);
    }

    [Fact]
    public async Task Create_PairsTournament_StillRegistersPlayers_WithoutATeam()
    {
        var h = new RegistrationsTestHarness();
        var org = await h.OwnOrganizationAsync();
        var doubles = await h.TournamentAsync(org);
        var ana = h.SeedPlayer(org, "Ana", "Gil");
        var bea = h.SeedPlayer(org, "Bea", "Paz");

        var registration = Assert.IsType<Created<TournamentRegistrationResponse>>(await RegistrationEndpoints.CreateAsync(
            doubles.Id, new CreateRegistrationBody([new(1, ana.Id.Value), new(2, bea.Id.Value)]), h.Sender, CancellationToken.None)).Value!;

        Assert.Null(registration.Team);
        Assert.Equal(2, registration.Participants.Count);
    }

    [Fact]
    public async Task Create_TeamOfAnotherSportOrOrganization_RejectedOrInactive_IsTeamNotFound()
    {
        var h = new RegistrationsTestHarness();
        var org = await h.OwnOrganizationAsync();
        var tournament = await h.TeamsTournamentAsync(org);
        var members = h.SeedPlayers(org, "Jugador", 2);
        var candidates = new[]
        {
            h.SeedTeam(org, "Rugby", members, sportId: Rugby),
            h.SeedTeam(Guid.NewGuid(), "Ajenos", []),
            h.SeedTeam(org, "Rechazados", members, TeamStatus.Rejected),
            h.SeedTeam(org, "Inactivos", members, isActive: false),
        };

        foreach (var team in candidates.Select(t => t.Id.Value).Append(Guid.NewGuid()))
            AssertProblem(
                await RegistrationEndpoints.CreateAsync(tournament.Id, new CreateRegistrationBody(null, TeamId: team), h.Sender, CancellationToken.None),
                StatusCodes.Status404NotFound,
                "registrations.team_not_found");
        Assert.Empty(h.Registrations.Writes);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    public async Task Create_TeamSizeOutsideTheTournamentsRange_IsRefused(int count)
    {
        var h = new RegistrationsTestHarness();
        var org = await h.OwnOrganizationAsync();
        var tournament = await h.TeamsTournamentAsync(org, minMembers: 2, maxMembers: 3);
        var team = h.SeedTeam(org, "Halcones", h.SeedPlayers(org, "Jugador", count));

        AssertProblem(
            await RegistrationEndpoints.CreateAsync(tournament.Id, new CreateRegistrationBody(null, TeamId: team.Id.Value), h.Sender, CancellationToken.None),
            StatusCodes.Status400BadRequest,
            "registrations.team_size_out_of_range");
        Assert.Empty(h.Registrations.Writes);
    }

    [Fact]
    public async Task Create_AMemberAlreadyInAnotherTeamOfTheTournament_IsMemberAlreadyRegistered()
    {
        var h = new RegistrationsTestHarness();
        var org = await h.OwnOrganizationAsync();
        var tournament = await h.TeamsTournamentAsync(org);
        var shared = h.SeedPlayer(org, "Compartido", "Uno");
        var first = h.SeedTeam(org, "Halcones", [shared, h.SeedPlayer(org, "Ana", "Gil")]);
        var second = h.SeedTeam(org, "Águilas", [h.SeedPlayer(org, "Bea", "Paz"), shared]);
        h.SeedTeamRegistration(tournament, RegistrationStatus.Pending, first);

        AssertProblem(
            await RegistrationEndpoints.CreateAsync(tournament.Id, new CreateRegistrationBody(null, TeamId: second.Id.Value), h.Sender, CancellationToken.None),
            StatusCodes.Status409Conflict,
            "registrations.member_already_registered");

        // In another tournament the same player may play for the second team (S3).
        var other = await h.TeamsTournamentAsync(org);
        Assert.IsType<Created<TournamentRegistrationResponse>>(
            await RegistrationEndpoints.CreateAsync(other.Id, new CreateRegistrationBody(null, TeamId: second.Id.Value), h.Sender, CancellationToken.None));
    }

    [Fact]
    public async Task Create_TheSameTeamTwice_IsTeamAlreadyRegistered_UntilItsRegistrationIsCancelled()
    {
        var h = new RegistrationsTestHarness();
        var org = await h.OwnOrganizationAsync();
        var tournament = await h.TeamsTournamentAsync(org);
        var team = h.SeedTeam(org, "Halcones", h.SeedPlayers(org, "Jugador", 2));
        var first = h.SeedTeamRegistration(tournament, RegistrationStatus.Confirmed, team);

        AssertProblem(
            await RegistrationEndpoints.CreateAsync(tournament.Id, new CreateRegistrationBody(null, TeamId: team.Id.Value), h.Sender, CancellationToken.None),
            StatusCodes.Status409Conflict,
            "registrations.team_already_registered");

        h.Registrations.SeedChange(first.Registration.Id.Value, RegistrationStatus.Cancelled);
        Assert.IsType<Created<TournamentRegistrationResponse>>(
            await RegistrationEndpoints.CreateAsync(tournament.Id, new CreateRegistrationBody(null, TeamId: team.Id.Value), h.Sender, CancellationToken.None));
    }

    [Fact]
    public async Task Create_PendingTeam_StaysPendingEvenWhenConfirmedIsRequested_AndConfirmingApprovesTheTeamAndItsPendingPlayers()
    {
        var h = new RegistrationsTestHarness();
        var org = await h.OwnOrganizationAsync();
        var tournament = await h.TeamsTournamentAsync(org);
        var pendingPlayer = h.SeedPlayer(org, "Bea", "Pendiente", status: PlayerStatus.PendingApproval);
        var activePlayer = h.SeedPlayer(org, "Ana", "Activa");
        var team = h.SeedTeam(org, "Halcones", [pendingPlayer, activePlayer], TeamStatus.PendingApproval);
        h.Tournaments.Users.Clock.UtcNow = Now.AddHours(1);

        var created = Assert.IsType<Created<TournamentRegistrationResponse>>(await RegistrationEndpoints.CreateAsync(
            tournament.Id, new CreateRegistrationBody(null, "confirmed", TeamId: team.Id.Value), h.Sender, CancellationToken.None)).Value!;

        Assert.Equal("pending", created.Status);
        Assert.Equal("pending_approval", created.Team!.Status);
        Assert.Equal(TeamStatus.PendingApproval, h.Teams.Find(team.Id)!.Status);

        var confirmed = Assert.IsType<Ok<TournamentRegistrationResponse>>(
            await RegistrationEndpoints.ConfirmAsync(tournament.Id, created.Id, null, h.Sender, CancellationToken.None)).Value!;

        Assert.Equal(("confirmed", "active"), (confirmed.Status, confirmed.Team!.Status));
        Assert.Equal((TeamStatus.Active, Now.AddHours(1)), (h.Teams.Find(team.Id)!.Status, h.Teams.Find(team.Id)!.UpdatedAtUtc));
        Assert.Equal(PlayerStatus.Active, h.Players.Find(pendingPlayer.Id)!.Status);
        Assert.Equal([$"status:{team.Id}"], h.Teams.Writes);
        Assert.Equal([$"status:{pendingPlayer.Id}"], h.Players.Writes);
    }

    [Fact]
    public async Task Create_ActiveTeamRequestedConfirmed_IsConfirmed()
    {
        var h = new RegistrationsTestHarness();
        var org = await h.OwnOrganizationAsync();
        var tournament = await h.TeamsTournamentAsync(org);
        var team = h.SeedTeam(org, "Halcones", h.SeedPlayers(org, "Jugador", 2));

        var created = Assert.IsType<Created<TournamentRegistrationResponse>>(await RegistrationEndpoints.CreateAsync(
            tournament.Id, new CreateRegistrationBody(null, "confirmed", TeamId: team.Id.Value), h.Sender, CancellationToken.None)).Value!;

        Assert.Equal("confirmed", created.Status);
        Assert.Empty(h.Teams.Writes);
    }

    [Fact]
    public async Task Create_TeamLargerThanSixteen_FillsOneSlotPerMember()
    {
        var h = new RegistrationsTestHarness();
        var org = await h.OwnOrganizationAsync();
        var tournament = await h.TeamsTournamentAsync(org, maxMembers: Team.MaxMembers);
        var team = h.SeedTeam(org, "Rugby XV", h.SeedPlayers(org, "Jugador", 23));

        var created = Assert.IsType<Created<TournamentRegistrationResponse>>(await RegistrationEndpoints.CreateAsync(
            tournament.Id, new CreateRegistrationBody(null, TeamId: team.Id.Value), h.Sender, CancellationToken.None)).Value!;

        Assert.Equal(Enumerable.Range(1, 23), created.Participants.Select(p => p.SlotNumber));
    }

    [Fact]
    public async Task DrawParticipants_NameTeamRegistrationsByTheTeam_AndKeepTheSeed()
    {
        var h = new RegistrationsTestHarness();
        var org = await h.OwnOrganizationAsync();
        var tournament = await h.TeamsTournamentAsync(org);
        var members = h.SeedPlayers(org, "Jugador", 2);
        var team = h.SeedTeam(org, "Halcones", members);
        var registration = h.SeedTeamRegistration(tournament, RegistrationStatus.Confirmed, team);
        Assert.IsType<NoContent>(await RegistrationEndpoints.SetSeedsAsync(
            tournament.Id, new RegistrationSeedsBody([new(registration.Registration.Id.Value, 1)]), h.Sender, CancellationToken.None));

        var participants = Assert.IsType<Ok<IReadOnlyList<DrawParticipantBody>>>(
            await RegistrationEndpoints.DrawParticipantsAsync(tournament.Id, h.Sender, CancellationToken.None)).Value!;

        var participant = Assert.Single(participants);
        Assert.Equal((registration.Registration.Id.Value.ToString(), "Halcones", 1), (participant.Id, participant.DisplayName, participant.SeedRank));
        Assert.Equal(members.Select(m => m.DisplayName), participant.Members!);
    }

    [Fact]
    public async Task TournamentTeamSize_IsStoredForTeamsTournaments_ValidatedAndClearedForOtherModalities()
    {
        var h = new RegistrationsTestHarness();
        var org = await h.OwnOrganizationAsync();

        var teams = await CreateTournamentAsync(h, org, TeamsModality, 5, 8);
        // Another month: the organization's initial plan allows one tournament per calendar month.
        var doubles = await CreateTournamentAsync(h, org, DoublesModality, 5, 8, month: 2);

        Assert.Equal((5, 8), (Created(teams).TeamMinMembers, Created(teams).TeamMaxMembers));
        Assert.Equal(((int?)null, (int?)null), (Created(doubles).TeamMinMembers, Created(doubles).TeamMaxMembers));

        foreach (var (min, max) in new (int?, int?)[] { (0, 5), (1, 51), (6, 5) })
            AssertProblem(await CreateTournamentAsync(h, org, TeamsModality, min, max), StatusCodes.Status400BadRequest, "tournaments.invalid_team_size");

        var updated = await AdminTournamentsEndpointsExtensions.UpdateAsync(Created(teams).Id, UpdateRequest(Created(teams), 7, null), h.Sender, CancellationToken.None);
        Assert.Equal((7, (int?)null), (Assert.IsType<Ok<TournamentResponse>>(updated).Value!.TeamMinMembers, Assert.IsType<Ok<TournamentResponse>>(updated).Value!.TeamMaxMembers));
        AssertProblem(
            await AdminTournamentsEndpointsExtensions.UpdateAsync(Created(teams).Id, UpdateRequest(Created(teams), 9, 8), h.Sender, CancellationToken.None),
            StatusCodes.Status400BadRequest,
            "tournaments.invalid_team_size");
    }

    private static TournamentResponse Created(IResult result) => Assert.IsType<Created<TournamentResponse>>(result).Value!;

    private static Task<IResult> CreateTournamentAsync(RegistrationsTestHarness h, Guid org, Guid modality, int? min, int? max, int month = 1) =>
        AdminTournamentsEndpointsExtensions.CreateAsync(
            new CreateTournamentRequest(
                org, "Liga", null, null, Futbol, null, null, modality, null, null, null,
                new DateOnly(2027, month, 10), new DateOnly(2027, month, 12), null, null, 8, null, null, null, null, null, null, null, null, null,
                true, [], TeamMinMembers: min, TeamMaxMembers: max),
            h.Sender,
            CancellationToken.None);

    private static UpdateTournamentRequest UpdateRequest(TournamentResponse t, int? min, int? max) => new(
        t.Name, t.Key, t.ComplexId, t.SportId, t.CategoryId, t.GenderId, t.ModalityId, t.TournamentTypeId, t.RuleSetId, t.Status,
        t.StartDate, t.EndDate, t.RegistrationStartDate, t.RegistrationEndDate, t.MaxPairs, t.Description, t.Rules, t.ImageUrl,
        t.CoverImageUrl, t.RegistrationFeePerPair, t.PrizeMoney, t.PointsToAward, t.SumValue, t.Observations, t.IsActive, t.SelectedCourtIds,
        TeamMinMembers: min, TeamMaxMembers: max);
}
