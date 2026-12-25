using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using ZonarHub.ApiService.Endpoints.Admin.Circuit.Tournaments;
using ZonarHub.Application.Abstractions;
using ZonarHub.Application.Features.TournamentDraws;
using ZonarHub.Domain.Draws.Results;
using ZonarHub.Tests.Application.TournamentDraws;
using static ZonarHub.Tests.Application.TournamentDraws.TournamentDrawBodies;

namespace ZonarHub.Tests.Api.TournamentDraws;

/// <summary>
/// Goal-scored draws through the admin draw endpoints (S1-S3): the scoring kind and its sport default, goal results
/// with draws and penalties, the goals standings and the draw statistics, as serialized by the API.
/// </summary>
public class GoalDrawEndpointTests
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    private static TournamentDrawRequestBody WithKind(TournamentDrawRequestBody body, string? kind) =>
        body with { Options = (body.Options ?? new DrawOptionsBody()) with { Scoring = new ScoringOptionsBody(Kind: kind) } };

    private static MatchResultBody Goals(int home, int away, string? winnerSide = null, (int Home, int Away)? penalties = null) =>
        new("completed", null, winnerSide, Goals: new GoalScoreBody(home, away),
            Penalties: penalties is { } p ? new GoalScoreBody(p.Home, p.Away) : null);

    private static async Task<(TournamentDrawsTestHarness H, TournamentAdminDto Tournament)> GoalsTournamentAsync(
        ScoringKind sportKind = ScoringKind.Goals)
    {
        var h = new TournamentDrawsTestHarness();
        var tournament = await h.WithSportAsync(await h.OwnTournamentAsync(), "futbol", sportKind);
        return (h, tournament);
    }

    [Theory]
    [InlineData(ScoringKind.Goals, null, "goals")]
    [InlineData(ScoringKind.Sets, null, "sets")]
    [InlineData(ScoringKind.Goals, "sets", "sets")]
    [InlineData(ScoringKind.Sets, "goals", "goals")]
    public async Task PreviewAndSave_ScoringKind_DefaultsToTheTournamentSportsKind(ScoringKind sportKind, string? sent, string expected)
    {
        var (h, tournament) = await GoalsTournamentAsync(sportKind);

        var preview = Draw(await AdminTournamentDrawEndpointsExtensions.PreviewAsync(
            tournament.Id, WithKind(Knockout(4), sent), h.Sender, CancellationToken.None));
        var saved = Draw(await AdminTournamentDrawEndpointsExtensions.SaveAsync(
            tournament.Id, WithKind(Knockout(4), sent), h.Sender, CancellationToken.None));
        var read = Draw(await AdminTournamentDrawEndpointsExtensions.GetAsync(tournament.Id, h.Sender, CancellationToken.None));

        Assert.Equal(new ScoringOptionsResponse(expected, 3, true), preview.Options.Scoring);
        Assert.Equal(new ScoringOptionsResponse(expected, 3, true), saved.Options.Scoring);
        Assert.Equal(new ScoringOptionsResponse(expected, 3, true), read.Options.Scoring);
        Assert.Equal(expected == "goals" ? ScoringKind.Goals : ScoringKind.Sets, Assert.Single(h.Draws.SavedDrafts).Scoring.Kind);
    }

    [Fact]
    public async Task Preview_WithoutScoringSection_UsesTheSportsKind_AndAnUnknownSportScoresInSets()
    {
        var (h, tournament) = await GoalsTournamentAsync();
        var other = new TournamentDrawsTestHarness();
        var withoutSport = await other.OwnTournamentAsync();

        var goals = Draw(await AdminTournamentDrawEndpointsExtensions.PreviewAsync(
            tournament.Id, RoundRobin(3), h.Sender, CancellationToken.None));
        var sets = Draw(await AdminTournamentDrawEndpointsExtensions.PreviewAsync(
            withoutSport.Id, RoundRobin(3), other.Sender, CancellationToken.None));

        Assert.Equal("goals", goals.Options.Scoring.Kind);
        Assert.Equal("sets", sets.Options.Scoring.Kind);
    }

    [Theory]
    [InlineData("points")]
    [InlineData("Goals")]
    [InlineData("")]
    public async Task PreviewAndSave_UnknownScoringKind_IsAValidationErrorWithoutSaving(string kind)
    {
        var (h, tournament) = await GoalsTournamentAsync();

        var preview = await AdminTournamentDrawEndpointsExtensions.PreviewAsync(
            tournament.Id, WithKind(Knockout(4), kind), h.Sender, CancellationToken.None);
        var save = await AdminTournamentDrawEndpointsExtensions.SaveAsync(
            tournament.Id, WithKind(Knockout(4), kind), h.Sender, CancellationToken.None);

        AssertProblem(preview, StatusCodes.Status400BadRequest, "draws.invalid_scoring_kind");
        AssertProblem(save, StatusCodes.Status400BadRequest, "draws.invalid_scoring_kind");
        Assert.Equal("draws.errors.invalid_scoring_kind", ((ProblemHttpResult)save).ProblemDetails.Detail);
        Assert.Empty(h.Draws.Writes);
    }

    [Fact]
    public async Task RecordResult_GroupDraw_IsStoredWithoutWinner_AndTheGoalsStandingsAndStatisticsCountIt()
    {
        var (h, tournament) = await GoalsTournamentAsync();
        h.Draws.SeedDraft(tournament, WithKind(Groups(8), "goals"));
        var match = Draw(await AdminTournamentDrawEndpointsExtensions.GetAsync(tournament.Id, h.Sender, CancellationToken.None))
            .Phases[0].Rounds[0].Matches[0];

        var draw = Draw(await AdminTournamentDrawEndpointsExtensions.RecordResultAsync(
            tournament.Id, match.Id, Goals(1, 1), h.Sender, CancellationToken.None));

        var stored = Assert.Single(h.Draws.UpsertedResults).Result;
        Assert.Equal((MatchStatus.Completed, (MatchSide?)null, new GoalScore(1, 1), (GoalScore?)null),
            (stored.Status, stored.WinnerSide, stored.Goals, stored.Penalties));
        var result = Match(draw, match.Id).Result!;
        Assert.Equal(("completed", (string?)null, new GoalScoreBody(1, 1), (GoalScoreBody?)null),
            (result.Status, result.WinnerSide, result.Goals, result.Penalties));
        Assert.Empty(result.Sets);

        var rows = draw.Phases[0].Groups.Single(g => g.ParticipantIds.Contains(match.Home.ParticipantId!)).Standings
            .Where(row => row.Played == 1)
            .ToList();
        Assert.Equal(2, rows.Count);
        Assert.All(rows, row => Assert.Equal((1, 0, 0, 1, 1, 1, 1), (row.Played, row.Won, row.Lost, row.Drawn, row.GoalsFor, row.GoalsAgainst, row.Points)));
        Assert.Equal(
            [match.Home.ParticipantId, match.Away.ParticipantId],
            draw.Statistics.Select(row => row.ParticipantId).Order(StringComparer.Ordinal));
        Assert.All(draw.Statistics, row => Assert.Equal((1, 0, 1, 1, 1, 1, 0), (row.Played, row.Won, row.Drawn, row.Points, row.GoalsFor, row.GoalsAgainst, row.Lost)));
    }

    [Fact]
    public async Task RecordResult_GoalsWinWithoutWinnerSide_TakesTheWinnerFromTheGoals()
    {
        var (h, tournament) = await GoalsTournamentAsync();
        h.Draws.SeedDraft(tournament, WithKind(Knockout(4), "goals"));

        var draw = Draw(await AdminTournamentDrawEndpointsExtensions.RecordResultAsync(
            tournament.Id, "KO-R1-M1", Goals(0, 2), h.Sender, CancellationToken.None));

        var first = Match(draw, "KO-R1-M1");
        Assert.Equal("away", first.Result!.WinnerSide);
        Assert.Equal(first.Away.ParticipantId, Match(draw, "KO-R2-M1").Home.ResolvedParticipantId);
        Assert.Equal(MatchSide.Away, Assert.Single(h.Draws.UpsertedResults).Result.WinnerSide);
    }

    [Fact]
    public async Task RecordResult_KnockoutDraw_IsDecidedOnPenalties()
    {
        var (h, tournament) = await GoalsTournamentAsync();
        h.Draws.SeedDraft(tournament, WithKind(Knockout(4), "goals"));

        var missing = await AdminTournamentDrawEndpointsExtensions.RecordResultAsync(
            tournament.Id, "KO-R1-M1", Goals(1, 1), h.Sender, CancellationToken.None);
        AssertProblem(missing, StatusCodes.Status400BadRequest, "draws.results.penalties_required");
        Assert.Empty(h.Draws.Writes);

        var draw = Draw(await AdminTournamentDrawEndpointsExtensions.RecordResultAsync(
            tournament.Id, "KO-R1-M1", Goals(1, 1, penalties: (4, 3)), h.Sender, CancellationToken.None));

        var first = Match(draw, "KO-R1-M1");
        Assert.Equal(("home", new GoalScoreBody(1, 1), new GoalScoreBody(4, 3)), (first.Result!.WinnerSide, first.Result.Goals, first.Result.Penalties));
        Assert.Equal(first.Home.ParticipantId, Match(draw, "KO-R2-M1").Home.ResolvedParticipantId);
    }

    public static TheoryData<string, string, MatchResultBody, string> Rejected => new()
    {
        { "goals in a sets draw", "sets", Goals(2, 1, "home") with { Sets = [new SetScoreBody(6, 4), new SetScoreBody(6, 4)] }, "draws.results.goals_not_allowed" },
        { "penalties in a sets draw", "sets", Completed() with { Penalties = new GoalScoreBody(4, 3) }, "draws.results.penalties_not_allowed" },
        { "sets in a goals draw", "goals", Completed(), "draws.results.invalid_set" },
        { "completed without goals", "goals", new MatchResultBody("completed", null, "home"), "draws.results.goals_required" },
        { "winner against the goals", "goals", Goals(2, 1, "away"), "draws.results.winner_mismatch" },
        { "goals over 99", "goals", Goals(100, 1), "draws.results.invalid_goals" },
        { "penalties after a win", "goals", Goals(2, 1, penalties: (4, 3)), "draws.results.penalties_not_allowed" },
        { "level penalties", "goals", Goals(1, 1, penalties: (3, 3)), "draws.results.invalid_goals" },
        { "walkover with goals", "goals", new MatchResultBody("walkover", null, "home", Goals: new GoalScoreBody(3, 0)), "draws.results.goals_not_allowed" },
    };

    [Theory]
    [MemberData(nameof(Rejected))]
    public async Task RecordResult_InvalidGoalResult_MapsTheDomainCodeWithoutWriting(string scenario, string kind, MatchResultBody body, string code)
    {
        var (h, tournament) = await GoalsTournamentAsync();
        h.Draws.SeedDraft(tournament, WithKind(Knockout(4), kind));

        var result = await AdminTournamentDrawEndpointsExtensions.RecordResultAsync(
            tournament.Id, "KO-R1-M1", body, h.Sender, CancellationToken.None);

        AssertProblem(result, StatusCodes.Status400BadRequest, code);
        Assert.True(h.Draws.Writes.Count == 0, scenario);
    }

    [Fact]
    public async Task GoalsDrawJson_AddsTheGoalsFields_AndTheStatisticsRows()
    {
        var (h, tournament) = await GoalsTournamentAsync();
        h.Draws.SeedDraft(tournament, WithKind(RoundRobin(3), "goals"));
        var matches = Draw(await AdminTournamentDrawEndpointsExtensions.GetAsync(tournament.Id, h.Sender, CancellationToken.None))
            .Phases[0].Rounds.SelectMany(r => r.Matches).Where(m => m.Away.Kind != "bye").ToList();
        await AdminTournamentDrawEndpointsExtensions.RecordResultAsync(tournament.Id, matches[0].Id, Goals(3, 1), h.Sender, CancellationToken.None);
        await AdminTournamentDrawEndpointsExtensions.RecordResultAsync(
            tournament.Id, matches[1].Id, new MatchResultBody("inProgress", null, null, Goals: new GoalScoreBody(0, 1)), h.Sender, CancellationToken.None);

        using var json = JsonDocument.Parse(JsonSerializer.Serialize(Draw(
            await AdminTournamentDrawEndpointsExtensions.GetAsync(tournament.Id, h.Sender, CancellationToken.None)), Web));
        var root = json.RootElement;

        Assert.Equal(
            ["status", "format", "participationFormat", "randomizationMode", "seed", "publishedAt", "options", "participants", "phases", "statistics", "separationConflicts"],
            Names(root));
        Assert.Equal(["kind", "bestOf", "thirdSetSuperTiebreak"], Names(root.GetProperty("options").GetProperty("scoring")));
        Assert.Equal("goals", root.GetProperty("options").GetProperty("scoring").GetProperty("kind").GetString());
        var standing = root.GetProperty("phases")[0].GetProperty("groups")[0].GetProperty("standings")[0];
        Assert.Equal(
            ["participantId", "played", "won", "lost", "setsFor", "setsAgainst", "gamesFor", "gamesAgainst", "position", "drawn", "goalsFor", "goalsAgainst", "points"],
            Names(standing));
        Assert.Equal(3, standing.GetProperty("points").GetInt32());
        var statistics = root.GetProperty("statistics").EnumerateArray().ToList();
        Assert.Equal(2, statistics.Count);
        Assert.Equal(
            ["participantId", "played", "won", "lost", "setsFor", "setsAgainst", "gamesFor", "gamesAgainst", "drawn", "goalsFor", "goalsAgainst", "points"],
            Names(statistics[0]));
        Assert.Equal((3, 1, 3), (statistics[0].GetProperty("goalsFor").GetInt32(), statistics[0].GetProperty("goalsAgainst").GetInt32(), statistics[0].GetProperty("points").GetInt32()));

        var results = root.GetProperty("phases")[0].GetProperty("rounds").EnumerateArray()
            .SelectMany(r => r.GetProperty("matches").EnumerateArray())
            .Select(m => m.GetProperty("result"))
            .Where(r => r.ValueKind == JsonValueKind.Object)
            .ToList();
        Assert.Equal(["status", "sets", "winnerSide", "courtName", "scheduledAt", "startedAt", "finishedAt", "goals"], Names(results[0]));
        Assert.Equal(["home", "away"], Names(results[0].GetProperty("goals")));
        Assert.Equal("inProgress", results[1].GetProperty("status").GetString());
        Assert.Equal(1, results[1].GetProperty("goals").GetProperty("away").GetInt32());
    }

    [Fact]
    public async Task SetsDrawJson_KeepsItsStandingAndResultShape_AndListsSetStatistics()
    {
        var h = new TournamentDrawsTestHarness();
        var tournament = await h.OwnTournamentAsync();
        h.Draws.SeedDraft(tournament, RoundRobin(3));
        var match = Draw(await AdminTournamentDrawEndpointsExtensions.GetAsync(tournament.Id, h.Sender, CancellationToken.None))
            .Phases[0].Rounds.SelectMany(r => r.Matches).First(m => m.Away.Kind != "bye");
        await AdminTournamentDrawEndpointsExtensions.RecordResultAsync(tournament.Id, match.Id, Completed(), h.Sender, CancellationToken.None);

        using var json = JsonDocument.Parse(JsonSerializer.Serialize(Draw(
            await AdminTournamentDrawEndpointsExtensions.GetAsync(tournament.Id, h.Sender, CancellationToken.None)), Web));
        var root = json.RootElement;

        Assert.Equal("sets", root.GetProperty("options").GetProperty("scoring").GetProperty("kind").GetString());
        Assert.Equal(
            ["participantId", "played", "won", "lost", "setsFor", "setsAgainst", "gamesFor", "gamesAgainst", "position"],
            Names(root.GetProperty("phases")[0].GetProperty("groups")[0].GetProperty("standings")[0]));
        var statistics = root.GetProperty("statistics").EnumerateArray().ToList();
        Assert.Equal(
            ["participantId", "played", "won", "lost", "setsFor", "setsAgainst", "gamesFor", "gamesAgainst"],
            Names(statistics[0]));
        Assert.Equal(
            [(match.Home.ParticipantId!, 1, 0, 2, 0, 13, 10), (match.Away.ParticipantId!, 0, 1, 0, 2, 10, 13)],
            statistics.Select(s => (s.GetProperty("participantId").GetString()!, s.GetProperty("won").GetInt32(), s.GetProperty("lost").GetInt32(),
                s.GetProperty("setsFor").GetInt32(), s.GetProperty("setsAgainst").GetInt32(), s.GetProperty("gamesFor").GetInt32(), s.GetProperty("gamesAgainst").GetInt32())));
        var result = root.GetProperty("phases")[0].GetProperty("rounds").EnumerateArray()
            .SelectMany(r => r.GetProperty("matches").EnumerateArray())
            .Single(m => m.GetProperty("id").GetString() == match.Id)
            .GetProperty("result");
        Assert.Equal(["status", "sets", "winnerSide", "courtName", "scheduledAt", "startedAt", "finishedAt"], Names(result));
    }

    [Fact]
    public async Task Statistics_AreEmptyWhileNothingWasPlayed()
    {
        var h = new TournamentDrawsTestHarness();
        var tournament = await h.OwnTournamentAsync();

        var draw = Draw(await AdminTournamentDrawEndpointsExtensions.PreviewAsync(tournament.Id, Groups(8), h.Sender, CancellationToken.None));

        Assert.Empty(draw.Statistics);
    }

    private static TournamentDrawResponse Draw(IResult result) =>
        Assert.IsType<Ok<TournamentDrawResponse>>(result).Value!;

    private static DrawMatchResponse Match(TournamentDrawResponse draw, string matchId) =>
        draw.Phases.SelectMany(p => p.Rounds).SelectMany(r => r.Matches).Single(m => m.Id == matchId);

    private static List<string> Names(JsonElement element) =>
        element.EnumerateObject().Select(property => property.Name).ToList();

    private static void AssertProblem(IResult result, int status, string code)
    {
        var problem = Assert.IsType<ProblemHttpResult>(result);
        Assert.Equal(status, problem.StatusCode);
        Assert.Equal(code, problem.ProblemDetails.Extensions["code"]);
    }
}
