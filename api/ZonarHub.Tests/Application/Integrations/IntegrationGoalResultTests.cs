using System.Text.Json;
using ZonarHub.Application.Abstractions;
using ZonarHub.Application.Features.ApiKeys;
using ZonarHub.Application.Features.Integrations;
using ZonarHub.Application.Features.TournamentDraws;
using ZonarHub.Domain.Draws.Results;
using ZonarHub.Tests.Application.TournamentDraws;
using static ZonarHub.Tests.Application.TournamentDraws.TournamentDrawBodies;

namespace ZonarHub.Tests.Application.Integrations;

/// <summary>
/// Integration API v1 with goal results (S3): the record-result body accepts goals and penalties, the reads return them,
/// and a draw counts as played. Set bodies keep their idempotency hash.
/// </summary>
public class IntegrationGoalResultTests
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);
    private static readonly IntegrationResultSourceBody Source = new("whatsapp", "wamid.123", "Juan");

    private static TournamentDrawRequestBody GoalsDraw(TournamentDrawRequestBody body) =>
        body with { Options = (body.Options ?? new DrawOptionsBody()) with { Scoring = new ScoringOptionsBody(Kind: "goals") } };

    private static async Task<(IntegrationCaller Caller, TournamentAdminDto Tournament)> TournamentWithDrawAsync(
        IntegrationTestHarness h,
        TournamentDrawRequestBody draw)
    {
        var (organizationId, _) = await h.AdminOfNewOrganizationAsync();
        var key = await h.CreateKeyAsync(organizationId, "Bot", ApiKeyScopes.TournamentsRead, ApiKeyScopes.ResultsWrite);
        var tournament = h.Draw.Tournaments.Tournaments.Seed(organizationId, "Open");
        h.Draw.Draws.SeedDraft(tournament, draw);
        return (IntegrationTestHarness.Caller(key, organizationId), tournament);
    }

    [Fact]
    public async Task Record_KnockoutGoalsOnPenalties_ReturnsTheGoalsAndAdvancesTheWinner()
    {
        var h = new IntegrationTestHarness();
        var (caller, tournament) = await TournamentWithDrawAsync(h, GoalsDraw(Knockout(4)));
        var body = new IntegrationMatchResultBody(
            "completed", null, null, Source: Source, Goals: new GoalScoreBody(2, 2), Penalties: new GoalScoreBody(3, 5));

        var result = await h.Record.Handle(
            new RecordIntegrationMatchResultCommand(caller, tournament.Id, "KO-R1-M1", "key-1", body), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.Error.Code : null);
        var match = result.Value.Response.Match;
        Assert.Equal(("played", "away", new GoalScoreBody(2, 2), new GoalScoreBody(3, 5)),
            (match.Status, match.Result!.WinnerSide, match.Result.Goals, match.Result.Penalties));
        Assert.Equal(match.Participants[1].Name, result.Value.Response.NextMatch!.Participants.Single().Name);
        Assert.Equal(new GoalScore(2, 2), Assert.Single(h.Draw.Draws.UpsertedResults).Result.Goals);
    }

    [Fact]
    public async Task Record_KnockoutDrawWithoutPenalties_IsRejectedAndReleasesTheKey()
    {
        var h = new IntegrationTestHarness();
        var (caller, tournament) = await TournamentWithDrawAsync(h, GoalsDraw(Knockout(4)));
        var body = new IntegrationMatchResultBody("completed", null, null, Source: Source, Goals: new GoalScoreBody(1, 1));

        var result = await h.Record.Handle(
            new RecordIntegrationMatchResultCommand(caller, tournament.Id, "KO-R1-M1", "key-1", body), CancellationToken.None);

        IntegrationTestHarness.AssertFailure(result, "draws.results.penalties_required");
        Assert.Empty(h.Draw.Draws.Writes);
    }

    [Fact]
    public async Task Matches_GroupDraw_IsPlayed_AndCarriesItsGoals()
    {
        var h = new IntegrationTestHarness();
        var (caller, tournament) = await TournamentWithDrawAsync(h, GoalsDraw(RoundRobin(4)));
        var matchId = (await h.ListMatches.Handle(new ListIntegrationMatchesQuery(caller, tournament.Id, null, null), CancellationToken.None))
            .Value.Items[0].MatchId;
        h.Draw.Draws.SeedResult(tournament.Id, new MatchResult(matchId, MatchStatus.Completed) { Goals = new GoalScore(1, 1) });

        var played = await h.ListMatches.Handle(new ListIntegrationMatchesQuery(caller, tournament.Id, "played", null), CancellationToken.None);

        var match = Assert.Single(played.Value.Items);
        Assert.Equal((matchId, "completed", (string?)null, new GoalScoreBody(1, 1)), (match.MatchId, match.Result!.Status, match.Result.WinnerSide, match.Result.Goals));
        using var json = JsonDocument.Parse(JsonSerializer.Serialize(match, Web));
        Assert.False(json.RootElement.GetProperty("result").TryGetProperty("penalties", out _));
    }

    [Fact]
    public void RequestHash_OfASetsBody_IsUnchanged_SoStoredIdempotencyKeysStillReplay()
    {
        // The hash a sets body had before goals and penalties existed (they are omitted from the hashed JSON when null).
        var body = new IntegrationMatchResultBody(
            "completed", [new SetScoreBody(6, 4), new SetScoreBody(6, 3)], "home", Source: Source);
        var command = new RecordIntegrationMatchResultCommand(new IntegrationCaller(Guid.NewGuid(), Guid.NewGuid()), Guid.Empty, "KO-R1-M1", "key-1", body);

        Assert.Equal("bce0728e67df6ba7f53ab7ab4efb1b52bc9c0c9241cfee9624290dd83707b7a2", RecordIntegrationMatchResultHandler.RequestHash(command));
        Assert.NotEqual(
            RecordIntegrationMatchResultHandler.RequestHash(command),
            RecordIntegrationMatchResultHandler.RequestHash(command with { Body = body with { Goals = new GoalScoreBody(1, 0) } }));
    }

    [Fact]
    public void ToResultBody_CarriesTheGoalsAndPenalties()
    {
        var body = new IntegrationMatchResultBody(
            "completed", null, "home", Source: Source, Goals: new GoalScoreBody(1, 1), Penalties: new GoalScoreBody(4, 2));

        Assert.Equal(
            new MatchResultBody("completed", null, "home", Goals: new GoalScoreBody(1, 1), Penalties: new GoalScoreBody(4, 2)),
            body.ToResultBody());
    }
}
