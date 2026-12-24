using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using ZonarHub.Application.Features.PublicRegistrations;
using ZonarHub.Application.Features.PublicTournaments;
using ZonarHub.Domain.Players;
using ZonarHub.Domain.Registrations;
using ZonarHub.Domain.Teams;
using ZonarHub.Tests.Application.PublicRegistrations;
using static ZonarHub.Tests.Api.Registrations.AdminPlayersEndpointTests;
using static ZonarHub.Tests.Application.PublicRegistrations.PublicRegistrationsTestHarness;
using static ZonarHub.Tests.Application.Registrations.RegistrationsTestHarness;
using Endpoints = ZonarHub.ApiService.Endpoints.Public.PublicRegistrationsEndpointsExtensions;

namespace ZonarHub.Tests.Api.PublicRegistrations;

/// <summary>
/// Public registration of a teams tournament (S2, S3, S4 of teams): the team search shows only id, name, member count and
/// whether the team is registered; a delegate registers an existing team or creates one, pending the organizer's approval.
/// </summary>
public class PublicTeamRegistrationEndpointTests
{
    private const string Contact = "delegado@club.test";

    // ---------- Team search ----------

    [Fact]
    public async Task SearchTeams_ReturnsOnlyIdNameMemberCountAndRegistration_OfActiveApprovedTeamsOfTheSport()
    {
        var h = new PublicRegistrationsTestHarness();
        var tournament = await h.TeamsTournamentAsync();
        var members = new[] { h.SeedPlayer("Ana", "Gil", "ana@club.test", documentId: "30111222"), h.SeedPlayer("Bea", "Paz") };
        var halcones = h.R.SeedTeam(h.Organization, "Los Halcones", members);
        var registered = h.R.SeedTeam(h.Organization, "Halcones B", [h.SeedPlayer("Carla", "Ruiz")]);
        h.R.SeedTeamRegistration(tournament, RegistrationStatus.Pending, registered);
        h.R.SeedTeam(h.Organization, "Halcones Pendientes", [], TeamStatus.PendingApproval);
        h.R.SeedTeam(h.Organization, "Halcones Rechazados", [], TeamStatus.Rejected);
        h.R.SeedTeam(h.Organization, "Halcones Inactivos", [], isActive: false);
        h.R.SeedTeam(h.Organization, "Halcones Rugby", [], sportId: Rugby);
        h.R.SeedTeam(Guid.NewGuid(), "Halcones Ajenos", []);
        var context = new DefaultHttpContext();

        var result = await Endpoints.SearchTeamsAsync(Slug, " HALCÓN ", context, h.Sender, CancellationToken.None);

        var found = Assert.IsType<Ok<PublicTeamSearchResponse>>(result).Value!;
        Assert.Equal(
            [new PublicTeamResponse(registered.Id.Value, "Halcones B", 1, true), new PublicTeamResponse(halcones.Id.Value, "Los Halcones", 2, false)],
            found.Items);
        var json = JsonSerializer.Serialize(found, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        using var document = JsonDocument.Parse(json);
        Assert.Equal(["id", "name", "memberCount", "alreadyRegistered"], document.RootElement.GetProperty("items")[0].EnumerateObject().Select(p => p.Name));
        foreach (var secret in members.Select(m => m.Id.Value.ToString()).Concat(["Ana", "ana@club.test", "30111222", h.Organization.ToString()]))
            Assert.DoesNotContain(secret, json, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("no-store", context.Response.Headers.CacheControl.ToString());
    }

    [Fact]
    public async Task SearchTeams_ReturnsAtMostEight_AndAShortQueryOrAHiddenTournamentIsRefused()
    {
        var h = new PublicRegistrationsTestHarness();
        await h.TeamsTournamentAsync();
        await h.TournamentAsync(slug: "hidden-cup-abc123", isPublic: false);
        foreach (var n in Enumerable.Range(1, 10))
            h.R.SeedTeam(h.Organization, $"Equipo {n:00}", []);

        var found = Assert.IsType<Ok<PublicTeamSearchResponse>>(
            await Endpoints.SearchTeamsAsync(Slug, "equipo", new DefaultHttpContext(), h.Sender, CancellationToken.None)).Value!;

        Assert.Equal(Enumerable.Range(1, 8).Select(n => $"Equipo {n:00}"), found.Items.Select(t => t.Name));
        AssertProblem(
            await Endpoints.SearchTeamsAsync(Slug, " eq ", new DefaultHttpContext(), h.Sender, CancellationToken.None),
            StatusCodes.Status400BadRequest,
            "public_registrations.search_too_short");
        AssertProblem(
            await Endpoints.SearchTeamsAsync("hidden-cup-abc123", "equipo", new DefaultHttpContext(), h.Sender, CancellationToken.None),
            StatusCodes.Status404NotFound,
            PublicTournamentErrors.NotFound.Code);
    }

    // ---------- Info ----------

    [Fact]
    public async Task Info_TeamsTournament_CarriesTheTeamSize()
    {
        var h = new PublicRegistrationsTestHarness();
        await h.TeamsTournamentAsync(minMembers: 5, maxMembers: 8);

        var info = Assert.IsType<Ok<PublicRegistrationInfoResponse>>(
            await Endpoints.GetInfoAsync(Slug, new DefaultHttpContext(), h.Sender, CancellationToken.None)).Value!;

        Assert.Equal((5, 8), (info.TeamMinMembers, info.TeamMaxMembers));
    }

    // ---------- Submit ----------

    [Fact]
    public async Task Submit_ExistingTeam_RegistersItsMembersPending_WithAnyMemberWithAnEmailAsContact()
    {
        var h = new PublicRegistrationsTestHarness();
        var tournament = await h.TeamsTournamentAsync(minMembers: 2, maxMembers: 3);
        var ana = h.SeedPlayer("Ana", "Gil");
        var bea = h.SeedPlayer("Bea", "Paz", "bea@club.test");
        var team = h.R.SeedTeam(h.Organization, "Halcones", [ana, bea]);
        var code = await CodeForPlayerAsync(h, bea);

        var result = await Endpoints.SubmitAsync(
            Slug,
            new PublicRegistrationBody(null, code, null, true, bea.Id.Value, Team: new PublicTeamBody(team.Id.Value)),
            h.Sender,
            CancellationToken.None);

        var submitted = Assert.IsType<Created<PublicRegistrationSubmittedResponse>>(result).Value!;
        Assert.Equal("pending", submitted.Status);
        var stored = h.R.Registrations.Find(Guid.Parse(submitted.Reference))!;
        Assert.Equal((team.Id, "bea@club.test", RegistrationSource.Public), (stored.TeamId!.Value, stored.ContactEmail, stored.Source));
        Assert.Equal([ana.Id, bea.Id], stored.Participants.Select(p => p.PlayerId));
        Assert.Empty(h.R.Teams.Writes);
        Assert.Empty(h.R.Players.Writes);
    }

    [Fact]
    public async Task Submit_NewTeam_CreatesAPendingTeamWithChosenAndTypedMembers_TypedOnesPendingPlayers()
    {
        var h = new PublicRegistrationsTestHarness();
        var tournament = await h.TeamsTournamentAsync();
        var ana = h.SeedPlayer("Ana", "Gil", "ana@club.test");
        var code = await h.CodeAsync(Contact);

        var result = await Endpoints.SubmitAsync(
            Slug,
            new PublicRegistrationBody(Contact, code, null, Team: new PublicTeamBody(
                Name: "  Los Cóndores ",
                Members: [new(0, null, null, PlayerId: ana.Id.Value), new(0, "Bea", "Paz", "bea@club.test"), new(0, "Carla", "Ruiz")])),
            h.Sender,
            CancellationToken.None);

        var submitted = Assert.IsType<Created<PublicRegistrationSubmittedResponse>>(result).Value!;
        var stored = h.R.Registrations.Find(Guid.Parse(submitted.Reference))!;
        var team = h.R.Teams.Find(stored.TeamId!.Value)!;
        Assert.Equal(("Los Cóndores", TeamStatus.PendingApproval, new ZonarHub.Domain.Sports.SportId(Futbol)), (team.Name, team.Status, team.SportId));
        Assert.Equal(stored.Participants.Select(p => p.PlayerId), team.Members);
        Assert.Equal(ana.Id, team.Members[0]);
        var typed = team.Members.Skip(1).Select(id => h.R.Players.Find(id)!).ToList();
        Assert.Equal(["Bea Paz", "Carla Ruiz"], typed.Select(p => p.DisplayName));
        Assert.All(typed, p => Assert.Equal(PlayerStatus.PendingApproval, p.Status));
        Assert.Equal("pending", submitted.Status);
        Assert.Equal(Contact, stored.ContactEmail);
    }

    [Fact]
    public async Task Submit_TeamsTournamentWithoutTeam_IsTeamRequired_AndOtherTournamentsRefuseATeam()
    {
        var h = new PublicRegistrationsTestHarness();
        await h.TeamsTournamentAsync();
        await h.TournamentAsync(slug: "dobles-cup-abc123");
        var team = h.R.SeedTeam(h.Organization, "Halcones", [h.SeedPlayer("Ana", "Gil")]);
        var code = await h.CodeAsync(Contact);
        var doublesCode = await h.CodeAsync(Contact, "dobles-cup-abc123");
        var before = h.StoreSnapshot();

        var withoutTeam = await Endpoints.SubmitAsync(
            Slug, new PublicRegistrationBody(Contact, code, [new(1, "Ana", "Gil"), new(2, "Bea", "Paz")]), h.Sender, CancellationToken.None);
        var withTeam = await Endpoints.SubmitAsync(
            "dobles-cup-abc123", new PublicRegistrationBody(Contact, doublesCode, null, Team: new PublicTeamBody(team.Id.Value)), h.Sender, CancellationToken.None);

        AssertProblem(withoutTeam, StatusCodes.Status400BadRequest, "registrations.team_required");
        AssertProblem(withTeam, StatusCodes.Status400BadRequest, "registrations.team_not_allowed");
        Assert.Equal(before, h.StoreSnapshot());
    }

    [Fact]
    public async Task Submit_NewTeamWithATakenName_IsNameTakenWithoutWriting()
    {
        var h = new PublicRegistrationsTestHarness();
        await h.TeamsTournamentAsync();
        h.R.SeedTeam(h.Organization, "Los Cóndores", []);
        var code = await h.CodeAsync(Contact);
        var before = h.StoreSnapshot();

        var result = await Endpoints.SubmitAsync(
            Slug,
            new PublicRegistrationBody(Contact, code, null, Team: new PublicTeamBody(Name: "los cóndores", Members: [new(0, "Bea", "Paz")])),
            h.Sender,
            CancellationToken.None);

        AssertProblem(result, StatusCodes.Status409Conflict, "teams.name_taken");
        Assert.Equal(before, h.StoreSnapshot());
    }

    [Fact]
    public async Task Submit_NewTeamWithoutName_IsNameRequired()
    {
        var h = new PublicRegistrationsTestHarness();
        await h.TeamsTournamentAsync();
        var code = await h.CodeAsync(Contact);

        AssertProblem(
            await Endpoints.SubmitAsync(
                Slug, new PublicRegistrationBody(Contact, code, null, Team: new PublicTeamBody(Name: " ", Members: [new(0, "Bea", "Paz")])), h.Sender, CancellationToken.None),
            StatusCodes.Status400BadRequest,
            "teams.name_required");
    }

    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    public async Task Submit_TeamSizeOutsideTheRange_IsRefusedWithoutWriting(int count)
    {
        var h = new PublicRegistrationsTestHarness();
        await h.TeamsTournamentAsync(minMembers: 2, maxMembers: 3);
        var code = await h.CodeAsync(Contact);
        var before = h.StoreSnapshot();

        var result = await Endpoints.SubmitAsync(
            Slug,
            new PublicRegistrationBody(Contact, code, null, Team: new PublicTeamBody(
                Name: "Cóndores", Members: Enumerable.Range(1, count).Select(n => new PublicParticipantBody(0, "Jugador", $"{n:00}")).ToList())),
            h.Sender,
            CancellationToken.None);

        AssertProblem(result, StatusCodes.Status400BadRequest, "registrations.team_size_out_of_range");
        Assert.Equal(before, h.StoreSnapshot());
    }

    [Fact]
    public async Task Submit_ExistingTeam_UnknownPendingOrOfAnotherSport_IsTeamNotFound()
    {
        var h = new PublicRegistrationsTestHarness();
        await h.TeamsTournamentAsync();
        var pending = h.R.SeedTeam(h.Organization, "Pendientes", [h.SeedPlayer("Ana", "Gil")], TeamStatus.PendingApproval);
        var rugby = h.R.SeedTeam(h.Organization, "Rugby", [h.SeedPlayer("Bea", "Paz")], sportId: Rugby);

        foreach (var id in new[] { pending.Id.Value, rugby.Id.Value, Guid.NewGuid() })
        {
            var code = await h.CodeAsync($"{Guid.NewGuid():N}@club.test");
            var email = h.Templates.Composed[^1].To;
            AssertProblem(
                await Endpoints.SubmitAsync(Slug, new PublicRegistrationBody(email, code, null, Team: new PublicTeamBody(id)), h.Sender, CancellationToken.None),
                StatusCodes.Status404NotFound,
                "registrations.team_not_found");
        }
    }

    [Fact]
    public async Task Submit_ExistingTeam_AlreadyRegisteredOrWithAMemberInAnotherTeam_IsAConflict()
    {
        var h = new PublicRegistrationsTestHarness();
        var tournament = await h.TeamsTournamentAsync();
        var shared = h.SeedPlayer("Compartido", "Uno");
        var registered = h.R.SeedTeam(h.Organization, "Halcones", [shared, h.SeedPlayer("Ana", "Gil")]);
        var other = h.R.SeedTeam(h.Organization, "Águilas", [h.SeedPlayer("Bea", "Paz"), shared]);
        h.R.SeedTeamRegistration(tournament, RegistrationStatus.Pending, registered);

        var code = await h.CodeAsync(Contact);
        AssertProblem(
            await Endpoints.SubmitAsync(Slug, new PublicRegistrationBody(Contact, code, null, Team: new PublicTeamBody(registered.Id.Value)), h.Sender, CancellationToken.None),
            StatusCodes.Status409Conflict,
            "registrations.team_already_registered");
        AssertProblem(
            await Endpoints.SubmitAsync(Slug, new PublicRegistrationBody(Contact, code, null, Team: new PublicTeamBody(other.Id.Value)), h.Sender, CancellationToken.None),
            StatusCodes.Status409Conflict,
            "registrations.member_already_registered");
    }

    [Fact]
    public async Task Submit_ContactPlayerOutsideTheTeam_IsContactPlayerUnavailable()
    {
        var h = new PublicRegistrationsTestHarness();
        await h.TeamsTournamentAsync();
        var outsider = h.SeedPlayer("Fer", "Ajeno", "fer@club.test");
        var team = h.R.SeedTeam(h.Organization, "Halcones", [h.SeedPlayer("Ana", "Gil", "ana@club.test")]);
        var code = await CodeForPlayerAsync(h, outsider);

        AssertProblem(
            await Endpoints.SubmitAsync(
                Slug, new PublicRegistrationBody(null, code, null, false, outsider.Id.Value, Team: new PublicTeamBody(team.Id.Value)), h.Sender, CancellationToken.None),
            StatusCodes.Status409Conflict,
            "public_registrations.contact_player_unavailable");
    }

    // ---------- Confirmed pairs ----------

    [Fact]
    public async Task ConfirmedPairs_NameTheTeam_AndKeepTheMembersBehindTheirConsent()
    {
        var h = new PublicRegistrationsTestHarness();
        var tournament = await h.TeamsTournamentAsync();
        var named = h.R.SeedTeam(h.Organization, "Los Halcones", [h.SeedPlayer("Ana", "Gil"), h.SeedPlayer("Bea", "Paz")]);
        var anonymous = h.R.SeedTeam(h.Organization, "Real Potrero", [h.SeedPlayer("Eva", "Sol"), h.SeedPlayer("Flor", "Luz")]);
        h.R.SeedTeamRegistration(tournament, RegistrationStatus.Confirmed, named, publicNameConsent: true);
        h.R.SeedTeamRegistration(tournament, RegistrationStatus.Confirmed, anonymous);
        h.R.SeedTeamRegistration(tournament, RegistrationStatus.Pending, h.R.SeedTeam(h.Organization, "Unidos FC", [h.SeedPlayer("Gala", "Mar")]));
        h.R.SeedRegistration(tournament, RegistrationStatus.Confirmed);

        var pairs = Assert.IsType<Ok<PublicConfirmedPairsResponse>>(
            await Endpoints.GetConfirmedPairsAsync(Slug, new DefaultHttpContext(), h.Sender, CancellationToken.None)).Value!;

        Assert.Equal(
            [
                (1, "Ana Gil / Bea Paz", "Los Halcones", (string?)null),
                (2, null, "Real Potrero", "public_registrations.confirmed_pairs.anonymous"),
                (3, null, null, "public_registrations.confirmed_pairs.anonymous"),
            ],
            pairs.Items.Select(p => (p.Position, p.DisplayName, p.TeamName, p.LabelKey)));
        Assert.Equal([["Ana Gil", "Bea Paz"], [], []], pairs.Items.Select(p => p.Members));
        var json = JsonSerializer.Serialize(pairs, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        Assert.Contains("\"teamName\":null", json, StringComparison.Ordinal);
        foreach (var secret in new[] { "Eva", "Flor", named.Id.Value.ToString(), anonymous.Id.Value.ToString() })
            Assert.DoesNotContain(secret, json, StringComparison.Ordinal);
    }

    private static async Task<string> CodeForPlayerAsync(PublicRegistrationsTestHarness h, Player player)
    {
        var sent = await h.SendCode.Handle(
            new SendPublicRegistrationCodeCommand(Slug, new PublicRegistrationCodeBody(null, player.Id.Value)), CancellationToken.None);
        Assert.True(sent.IsSuccess);
        return h.Templates.Composed[^1].Variables!["code"];
    }
}
