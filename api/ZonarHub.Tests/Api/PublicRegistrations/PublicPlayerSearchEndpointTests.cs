using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using ZonarHub.Application.Features.PublicRegistrations;
using ZonarHub.Application.Features.PublicTournaments;
using ZonarHub.Domain.Players;
using ZonarHub.Tests.Application.PublicRegistrations;
using static ZonarHub.Tests.Api.Registrations.AdminPlayersEndpointTests;
using static ZonarHub.Tests.Application.PublicRegistrations.PublicRegistrationsTestHarness;
using static ZonarHub.Tests.Application.Registrations.RegistrationsTestHarness;
using Endpoints = ZonarHub.ApiService.Endpoints.Public.PublicRegistrationsEndpointsExtensions;

namespace ZonarHub.Tests.Api.PublicRegistrations;

/// <summary>
/// Anonymous player search of a public tournament (S2 of registration-experience): only the listed fields of the active,
/// approved players of the tournament's organization, at least 3 characters, case- and accent-insensitive, at most 8.
/// </summary>
public class PublicPlayerSearchEndpointTests
{
    [Fact]
    public async Task Search_ReturnsOnlyIdNameClubCategoryGenderRegistrationAndMaskedEmail_OfActiveApprovedPlayers()
    {
        var h = new PublicRegistrationsTestHarness();
        await h.TournamentAsync();
        var ana = h.SeedPlayer("Ana", "Gil", "ana@club.test", "+54 11 5555", "30111222", new DateOnly(1990, 5, 1), Female, Fourth, "Norte");
        h.SeedPlayer("Ana", "Pendiente", status: PlayerStatus.PendingApproval);
        h.SeedPlayer("Ana", "Rechazada", status: PlayerStatus.Rejected);
        h.SeedPlayer("Ana", "Inactiva", isActive: false);
        var context = new DefaultHttpContext();

        var result = await Endpoints.SearchPlayersAsync(Slug, "  ana ", context, h.Sender, CancellationToken.None);

        var found = Assert.IsType<Ok<PublicPlayerSearchResponse>>(result).Value!;
        var item = Assert.Single(found.Items);
        Assert.Equal(new PublicPlayerResponse(ana.Id.Value, "Ana Gil", "Norte", "4ª", "female", false, "a•••@club.test"), item);
        var json = JsonSerializer.Serialize(found, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        using var document = JsonDocument.Parse(json);
        Assert.Equal(["items"], document.RootElement.EnumerateObject().Select(p => p.Name));
        Assert.Equal(
            ["id", "displayName", "clubName", "categoryName", "genderKey", "alreadyRegistered", "maskedEmail"],
            document.RootElement.GetProperty("items")[0].EnumerateObject().Select(p => p.Name));
        foreach (var secret in new[] { "ana@club.test", "+54 11", "30111222", "1990", h.Organization.ToString() })
            Assert.DoesNotContain(secret, json, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("no-store", context.Response.Headers.CacheControl.ToString());
    }

    [Fact]
    public async Task Search_PlayerWithoutClubCategoryOrGender_HasNullNames()
    {
        var h = new PublicRegistrationsTestHarness();
        await h.TournamentAsync();
        var bea = h.SeedPlayer("Bea", "Paz");

        var found = await SearchAsync(h, "bea");

        Assert.Equal([new PublicPlayerResponse(bea.Id.Value, "Bea Paz", null, null, null)], found.Items);
    }

    [Fact]
    public async Task Search_NoMatch_IsAnEmptyList()
    {
        var h = new PublicRegistrationsTestHarness();
        await h.TournamentAsync();
        h.SeedPlayer("Ana", "Gil");

        Assert.Empty((await SearchAsync(h, "zzz")).Items);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("ab")]
    [InlineData("  ab  ")]
    public async Task Search_FewerThanThreeCharacters_IsBadRequest(string? q)
    {
        var h = new PublicRegistrationsTestHarness();
        await h.TournamentAsync();
        h.SeedPlayer("Ab", "Ab");

        var result = await Endpoints.SearchPlayersAsync(Slug, q, new DefaultHttpContext(), h.Sender, CancellationToken.None);

        AssertProblem(result, StatusCodes.Status400BadRequest, "public_registrations.search_too_short");
        Assert.Equal("public_registrations.errors.search_too_short", Assert.IsType<ProblemHttpResult>(result).ProblemDetails.Detail);
    }

    [Theory]
    [InlineData("jose")]
    [InlineData("JOSÉ")]
    [InlineData("perez")]
    [InlineData("Pérez")]
    [InlineData("josé pé")]
    [InlineData("ose per")]
    public async Task Search_IsCaseAndAccentInsensitive_OverFirstLastAndDisplayName(string q)
    {
        var h = new PublicRegistrationsTestHarness();
        await h.TournamentAsync();
        var jose = h.SeedPlayer("José", "Pérez");
        h.SeedPlayer("Ana", "Gil");

        var found = await SearchAsync(h, q);

        Assert.Equal([jose.Id.Value], found.Items.Select(i => i.Id));
    }

    [Fact]
    public async Task Search_AccentInTheQuery_MatchesAStoredNameWithout()
    {
        var h = new PublicRegistrationsTestHarness();
        await h.TournamentAsync();
        var ana = h.SeedPlayer("Ana", "Gonzalez");

        Assert.Equal([ana.Id.Value], (await SearchAsync(h, "gonzález")).Items.Select(i => i.Id));
    }

    [Fact]
    public async Task Search_ReturnsAtMostEight_OrderedByLastAndFirstName()
    {
        var h = new PublicRegistrationsTestHarness();
        await h.TournamentAsync();
        foreach (var last in new[] { "Kappa", "Beta", "Iota", "Alfa", "Eta", "Gamma", "Delta", "Jota", "Zeta", "Theta" })
            h.SeedPlayer("Luis", last);

        var found = await SearchAsync(h, "luis");

        Assert.Equal(
            ["Luis Alfa", "Luis Beta", "Luis Delta", "Luis Eta", "Luis Gamma", "Luis Iota", "Luis Jota", "Luis Kappa"],
            found.Items.Select(i => i.DisplayName));
    }

    [Fact]
    public async Task Search_OnlyFindsPlayersOfTheTournamentsOrganization()
    {
        var h = new PublicRegistrationsTestHarness();
        var otherOrganization = Guid.NewGuid();
        await h.TournamentAsync();
        await h.TournamentAsync(slug: "other-cup-abc123", organization: otherOrganization);
        var own = h.SeedPlayer("Ana", "Gil");
        var foreign = h.SeedPlayer("Ana", "Gil", organization: otherOrganization);

        var ownResult = await SearchAsync(h, "ana gil");
        var otherResult = await SearchAsync(h, "ana gil", "other-cup-abc123");

        Assert.Equal([own.Id.Value], ownResult.Items.Select(i => i.Id));
        Assert.Equal([foreign.Id.Value], otherResult.Items.Select(i => i.Id));
    }

    [Theory]
    [InlineData("hidden-cup-abc123")]
    [InlineData("unknown-cup-abc123")]
    [InlineData("NOT A SLUG")]
    public async Task Search_TournamentOutsideTheShowcase_IsNotFound(string slug)
    {
        var h = new PublicRegistrationsTestHarness();
        await h.TournamentAsync(slug: "hidden-cup-abc123", isPublic: false);
        h.SeedPlayer("Ana", "Gil");

        var result = await Endpoints.SearchPlayersAsync(slug, "ana", new DefaultHttpContext(), h.Sender, CancellationToken.None);

        AssertProblem(result, StatusCodes.Status404NotFound, PublicTournamentErrors.NotFound.Code);
    }

    [Fact]
    public async Task Search_NotPublicTournament_IsNotFound_EvenWithAShortQuery()
    {
        var h = new PublicRegistrationsTestHarness();
        await h.TournamentAsync(slug: "hidden-cup-abc123", isPublic: false);

        var result = await Endpoints.SearchPlayersAsync("hidden-cup-abc123", "a", new DefaultHttpContext(), h.Sender, CancellationToken.None);

        AssertProblem(result, StatusCodes.Status404NotFound, PublicTournamentErrors.NotFound.Code);
    }

    private static async Task<PublicPlayerSearchResponse> SearchAsync(PublicRegistrationsTestHarness h, string q, string slug = Slug) =>
        Assert.IsType<Ok<PublicPlayerSearchResponse>>(
            await Endpoints.SearchPlayersAsync(slug, q, new DefaultHttpContext(), h.Sender, CancellationToken.None)).Value!;
}
