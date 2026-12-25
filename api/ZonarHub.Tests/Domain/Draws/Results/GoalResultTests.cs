using ZonarHub.Domain.Common;
using ZonarHub.Domain.Draws;
using ZonarHub.Domain.Draws.Results;
using static ZonarHub.Tests.Domain.Draws.DrawTestData;
using static ZonarHub.Tests.Domain.Draws.Results.ResultTestData;

namespace ZonarHub.Tests.Domain.Draws.Results;

/// <summary>
/// Goal-scored draws (S3): result validation with draws and penalties, the derived winner, the 3-1-0 standings and
/// knockout progression by penalties.
/// </summary>
public class GoalResultTests
{
    private static readonly ScoringRules Goals = new(kind: ScoringKind.Goals);
    private static readonly DateTime Start = new(2026, 11, 7, 18, 0, 0, DateTimeKind.Utc);

    private static MatchResult G(
        MatchStatus status,
        (int Home, int Away)? goals = null,
        MatchSide? winner = null,
        (int Home, int Away)? penalties = null) =>
        new("M", status, winnerSide: winner)
        {
            Goals = goals is { } g ? new GoalScore(g.Home, g.Away) : null,
            Penalties = penalties is { } p ? new GoalScore(p.Home, p.Away) : null,
        };

    public static TheoryData<string, MatchResult, bool> ValidResults => new()
    {
        { "2-1 home", G(MatchStatus.Completed, (2, 1), MatchSide.Home), false },
        { "0-3 away", G(MatchStatus.Completed, (0, 3), MatchSide.Away), true },
        { "99-0", G(MatchStatus.Completed, (99, 0), MatchSide.Home), false },
        { "1-1 draw in a group", G(MatchStatus.Completed, (1, 1)), true },
        { "0-0 draw in a group", G(MatchStatus.Completed, (0, 0)), true },
        { "1-1 in a knockout, 4-3 on penalties", G(MatchStatus.Completed, (1, 1), MatchSide.Home, (4, 3)), false },
        { "2-2 in a knockout, 2-4 on penalties", G(MatchStatus.Completed, (2, 2), MatchSide.Away, (2, 4)), false },
        { "walkover", G(MatchStatus.Walkover, winner: MatchSide.Away), true },
        { "abandoned with the score at the stop", G(MatchStatus.Retired, (0, 2), MatchSide.Home), false },
        { "abandoned before any goal", G(MatchStatus.Retired, winner: MatchSide.Away), true },
        { "scheduled", G(MatchStatus.Scheduled), true },
        { "scheduled with a score", G(MatchStatus.Scheduled, (0, 0)), false },
        { "in progress without a score", G(MatchStatus.InProgress), true },
        { "in progress 1-0", G(MatchStatus.InProgress, (1, 0)), false },
        { "finished after start", G(MatchStatus.Completed, (1, 0), MatchSide.Home) with { StartedAtUtc = Start, FinishedAtUtc = Start.AddMinutes(90) }, true },
    };

    public static TheoryData<string, MatchResult, bool, string> InvalidResults => new()
    {
        { "completed without goals", G(MatchStatus.Completed, winner: MatchSide.Home), false, "draws.results.goals_required" },
        { "completed with sets", new MatchResult("M", MatchStatus.Completed, [S(6, 4), S(6, 4)], MatchSide.Home) { Goals = new GoalScore(1, 0) }, false, "draws.results.invalid_set" },
        { "negative goals", G(MatchStatus.Completed, (-1, 0), MatchSide.Away), false, "draws.results.invalid_goals" },
        { "100 goals", G(MatchStatus.Completed, (100, 0), MatchSide.Home), false, "draws.results.invalid_goals" },
        { "negative live goals", G(MatchStatus.InProgress, (0, -1)), false, "draws.results.invalid_goals" },
        { "negative penalties", G(MatchStatus.Completed, (1, 1), MatchSide.Home, (5, -1)), false, "draws.results.invalid_goals" },
        { "draw in a knockout without penalties", G(MatchStatus.Completed, (1, 1)), false, "draws.results.penalties_required" },
        { "draw in a knockout with a winner but no penalties", G(MatchStatus.Completed, (1, 1), MatchSide.Home), false, "draws.results.penalties_required" },
        { "level penalties", G(MatchStatus.Completed, (1, 1), MatchSide.Home, (3, 3)), false, "draws.results.invalid_goals" },
        { "penalties after a group draw", G(MatchStatus.Completed, (1, 1), MatchSide.Home, (4, 3)), true, "draws.results.penalties_not_allowed" },
        { "penalties after a win", G(MatchStatus.Completed, (2, 1), MatchSide.Home, (4, 3)), false, "draws.results.penalties_not_allowed" },
        { "winner against the goals", G(MatchStatus.Completed, (2, 1), MatchSide.Away), false, "draws.results.winner_mismatch" },
        { "winner of a group draw", G(MatchStatus.Completed, (1, 1), MatchSide.Home), true, "draws.results.winner_mismatch" },
        { "winner against the penalties", G(MatchStatus.Completed, (1, 1), MatchSide.Away, (4, 3)), false, "draws.results.winner_mismatch" },
        { "completed win without winner", G(MatchStatus.Completed, (2, 1)), false, "draws.results.winner_required" },
        { "penalty win without winner", G(MatchStatus.Completed, (1, 1), penalties: (4, 3)), false, "draws.results.winner_required" },
        { "walkover without winner", G(MatchStatus.Walkover), true, "draws.results.winner_required" },
        { "walkover with goals", G(MatchStatus.Walkover, (3, 0), MatchSide.Home), true, "draws.results.goals_not_allowed" },
        { "walkover with penalties", G(MatchStatus.Walkover, winner: MatchSide.Home, penalties: (3, 0)), false, "draws.results.penalties_not_allowed" },
        { "walkover with sets", new MatchResult("M", MatchStatus.Walkover, [S(6, 0)], MatchSide.Home), false, "draws.results.sets_not_allowed_for_walkover" },
        { "abandoned without winner", G(MatchStatus.Retired, (1, 0)), false, "draws.results.winner_required" },
        { "abandoned with penalties", G(MatchStatus.Retired, (1, 1), MatchSide.Home, (4, 3)), false, "draws.results.penalties_not_allowed" },
        { "abandoned with sets", new MatchResult("M", MatchStatus.Retired, [S(6, 3)], MatchSide.Home), false, "draws.results.invalid_set" },
        { "in progress with a winner", G(MatchStatus.InProgress, (1, 0), MatchSide.Home), false, "draws.results.winner_not_allowed" },
        { "in progress with penalties", G(MatchStatus.InProgress, (1, 1), penalties: (2, 1)), false, "draws.results.penalties_not_allowed" },
        { "in progress with sets", new MatchResult("M", MatchStatus.InProgress, [S(3, 2)]), false, "draws.results.invalid_set" },
        { "scheduled with a winner", G(MatchStatus.Scheduled, winner: MatchSide.Home), true, "draws.results.winner_not_allowed" },
        { "scheduled with sets", new MatchResult("M", MatchStatus.Scheduled, [S(1, 0)]), true, "draws.results.sets_not_allowed_for_scheduled" },
        { "scheduled with penalties", G(MatchStatus.Scheduled, penalties: (1, 0)), false, "draws.results.penalties_not_allowed" },
        { "finished before started", G(MatchStatus.Completed, (1, 0), MatchSide.Home) with { StartedAtUtc = Start, FinishedAtUtc = Start.AddSeconds(-1) }, true, "draws.results.invalid_times" },
        { "unknown status", G((MatchStatus)99), true, "draws.results.invalid_status" },
    };

    [Theory]
    [MemberData(nameof(ValidResults))]
    public void Validate_GoalsDraw_AcceptsTheResult(string scenario, MatchResult result, bool drawAllowed)
    {
        var validation = MatchResultValidator.Validate(result, Goals, drawAllowed);

        Assert.True(validation.IsSuccess, $"{scenario}: {(validation.IsFailure ? validation.Error.Code : string.Empty)}");
    }

    [Theory]
    [MemberData(nameof(InvalidResults))]
    public void Validate_GoalsDraw_RejectsTheResultWithItsCode(string scenario, MatchResult result, bool drawAllowed, string code)
    {
        var validation = MatchResultValidator.Validate(result, Goals, drawAllowed);

        Assert.True(validation.IsFailure, scenario);
        Assert.Equal(code, validation.Error.Code);
        Assert.Equal(ErrorType.Validation, validation.Error.Type);
        Assert.Equal(code.Replace("draws.results.", "draws.errors.results.", StringComparison.Ordinal), validation.Error.MessageKey);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Validate_SetsDraw_RejectsGoalsAndPenalties(bool drawAllowed)
    {
        var sets = Completed(MatchSide.Home, S(6, 4), S(6, 3));

        Assert.Equal(
            "draws.results.goals_not_allowed",
            MatchResultValidator.Validate(sets with { Goals = new GoalScore(1, 0) }, ScoringRules.Default, drawAllowed).Error.Code);
        Assert.Equal(
            "draws.results.penalties_not_allowed",
            MatchResultValidator.Validate(sets with { Penalties = new GoalScore(4, 3) }, ScoringRules.Default, drawAllowed).Error.Code);
        Assert.Equal(
            "draws.results.winner_required",
            MatchResultValidator.Validate(new MatchResult("M", MatchStatus.Completed, [S(6, 4), S(6, 3)]), ScoringRules.Default, drawAllowed).Error.Code);
    }

    [Fact]
    public void ScoringRules_CarryTheKind_SetsByDefault()
    {
        Assert.Equal(ScoringKind.Sets, ScoringRules.Default.Kind);
        Assert.Equal(ScoringKind.Goals, Goals.Kind);
        Assert.NotEqual(ScoringRules.Default, new ScoringRules(kind: ScoringKind.Goals));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ScoringRules(kind: (ScoringKind)9));
    }

    public static TheoryData<string, MatchResult, MatchSide?> DerivedWinners => new()
    {
        { "home win", G(MatchStatus.Completed, (2, 1)), MatchSide.Home },
        { "away win", G(MatchStatus.Completed, (0, 1)), MatchSide.Away },
        { "penalties", G(MatchStatus.Completed, (1, 1), penalties: (4, 3)), MatchSide.Home },
        { "away on penalties", G(MatchStatus.Completed, (1, 1), penalties: (3, 5)), MatchSide.Away },
        { "level penalties stay undecided", G(MatchStatus.Completed, (1, 1), penalties: (3, 3)), null },
        { "draw", G(MatchStatus.Completed, (1, 1)), null },
        { "no goals", G(MatchStatus.Completed), null },
        { "sent winner kept", G(MatchStatus.Completed, (2, 1), MatchSide.Away), MatchSide.Away },
        { "not completed", G(MatchStatus.InProgress, (2, 1)), null },
        { "abandoned keeps its winner", G(MatchStatus.Retired, (0, 1), MatchSide.Home), MatchSide.Home },
    };

    [Theory]
    [MemberData(nameof(DerivedWinners))]
    public void WithDerivedWinner_GoalsDraw_TakesTheWinnerFromTheGoalsThenThePenalties(string scenario, MatchResult result, MatchSide? winner)
    {
        var derived = GoalScoring.WithDerivedWinner(result, Goals);

        Assert.True(winner == derived.WinnerSide, scenario);
        Assert.Equal((result.Status, result.Goals, result.Penalties), (derived.Status, derived.Goals, derived.Penalties));
    }

    [Fact]
    public void WithDerivedWinner_SetsDraw_ChangesNothing()
    {
        var result = G(MatchStatus.Completed, (2, 1));

        Assert.Same(result, GoalScoring.WithDerivedWinner(result, ScoringRules.Default));
    }

    // Standings

    /// <summary>One group of the given participants (seed rank = index), whose top two meet in a final.</summary>
    private static Draw SingleGroup(int count, Func<int, int?>? seedRank = null) =>
        Generate(Groups(Participants(count, seedRank ?? (i => i)), groupCount: 1, qualifiers: 2));

    /// <summary>A goals result where <paramref name="first"/> scored <paramref name="firstGoals"/> in their (first) match.</summary>
    private static MatchResult Score(
        Draw draw,
        string first,
        string second,
        int firstGoals,
        int secondGoals,
        (int First, int Second)? penalties = null)
    {
        var match = FindMatch(draw, first, second);
        var firstIsHome = SideOf(match, first) == MatchSide.Home;
        return ScoreMatch(match.Id, firstIsHome, firstGoals, secondGoals, penalties);
    }

    private static MatchResult ScoreMatch(string matchId, bool firstIsHome, int firstGoals, int secondGoals, (int First, int Second)? penalties = null)
    {
        GoalScore Oriented(int a, int b) => firstIsHome ? new GoalScore(a, b) : new GoalScore(b, a);
        var result = new MatchResult(matchId, MatchStatus.Completed)
        {
            Goals = Oriented(firstGoals, secondGoals),
            Penalties = penalties is { } p ? Oriented(p.First, p.Second) : null,
        };
        return GoalScoring.WithDerivedWinner(result, Goals);
    }

    private static MatchResult Walkover(Draw draw, string winner, string loser)
    {
        var match = FindMatch(draw, winner, loser);
        return new MatchResult(match.Id, MatchStatus.Walkover, winnerSide: SideOf(match, winner));
    }

    private static IReadOnlyList<string> Order(ResolvedDraw resolved) =>
        resolved.FindStandings("G", "A")!.Rows.Select(row => row.ParticipantId).ToList();

    [Fact]
    public void Resolve_GoalsGroup_CountsWinsDrawsWalkoversAndPoints()
    {
        var draw = SingleGroup(3);

        var resolved = Resolve(draw, [
            Score(draw, "p1", "p2", 3, 1),
            Score(draw, "p1", "p3", 1, 1),
            Walkover(draw, "p2", "p3"),
        ], Goals);

        var standings = resolved.FindStandings("G", "A")!;
        Assert.True(standings.IsComplete);
        Assert.Equal(
            [
                new StandingRow("p1", 1, 2, 1, 0, 0, 0, 0, 0, Drawn: 1, GoalsFor: 4, GoalsAgainst: 2, Points: 4),
                new StandingRow("p2", 2, 2, 1, 1, 0, 0, 0, 0, Drawn: 0, GoalsFor: 4, GoalsAgainst: 3, Points: 3),
                new StandingRow("p3", 3, 2, 0, 1, 0, 0, 0, 0, Drawn: 1, GoalsFor: 1, GoalsAgainst: 4, Points: 1),
            ],
            standings.Rows);
        Assert.Equal(2, standings.Rows[0].GoalDifference);
    }

    [Fact]
    public void Resolve_GoalsGroup_BreaksPointTiesByGoalDifference()
    {
        var draw = SingleGroup(3);

        var resolved = Resolve(draw, [Score(draw, "p1", "p3", 1, 0), Score(draw, "p2", "p3", 5, 0), Score(draw, "p1", "p2", 0, 0)], Goals);

        Assert.Equal(["p2", "p1", "p3"], Order(resolved));
    }

    [Fact]
    public void Resolve_GoalsGroup_BreaksGoalDifferenceTiesByGoalsFor()
    {
        var draw = SingleGroup(3);

        var resolved = Resolve(draw, [Score(draw, "p1", "p3", 1, 0), Score(draw, "p2", "p3", 3, 2), Score(draw, "p1", "p2", 1, 1)], Goals);

        Assert.Equal(["p2", "p1", "p3"], Order(resolved));
    }

    [Fact]
    public void Resolve_GoalsGroup_BreaksATwoWayTieByHeadToHead()
    {
        var draw = SingleGroup(4);

        var resolved = Resolve(draw, [
            Score(draw, "p2", "p1", 1, 0), Score(draw, "p1", "p3", 1, 0), Score(draw, "p1", "p4", 1, 0),
            Score(draw, "p2", "p3", 1, 0), Score(draw, "p4", "p2", 1, 0), Score(draw, "p3", "p4", 0, 0),
        ], Goals);

        Assert.Equal(["p2", "p1", "p4", "p3"], Order(resolved));
    }

    [Fact]
    public void Resolve_GoalsGroup_KeepsTheGroupOrderForAThreeWayTie()
    {
        var draw = SingleGroup(3, i => 4 - i);
        Assert.Equal(["p3", "p2", "p1"], GroupStage(draw).Groups[0].ParticipantIds);

        var resolved = Resolve(draw, [Score(draw, "p1", "p2", 1, 0), Score(draw, "p2", "p3", 1, 0), Score(draw, "p3", "p1", 1, 0)], Goals);

        Assert.Equal(["p3", "p2", "p1"], Order(resolved));
    }

    [Fact]
    public void Resolve_GoalsGroup_ADrawCountsAsDecided_SoTheGroupFeedsTheKnockout()
    {
        var draw = SingleGroup(3);

        var resolved = Resolve(draw, [Score(draw, "p1", "p2", 1, 1), Score(draw, "p1", "p3", 2, 0), Score(draw, "p2", "p3", 0, 0)], Goals);

        Assert.True(resolved.FindStandings("G", "A")!.IsComplete);
        var final = Match(resolved, "KO-R1-M1");
        Assert.Equal(("p1", "p2"), (final.HomeParticipantId, final.AwayParticipantId));
        var draws = resolved.Matches.Where(match => match.GroupId is not null && match.Result!.Goals!.Home == match.Result.Goals.Away).ToList();
        Assert.All(draws, match => Assert.Null(match.WinnerParticipantId));
        Assert.All(draws, match => Assert.Null(match.LoserParticipantId));
    }

    [Fact]
    public void Resolve_GoalsKnockout_PenaltiesDecideWhoAdvances()
    {
        var draw = Generate(SingleElimination(Participants(4, i => i)));
        var semifinal = Knockout(draw).Rounds[0].Matches[0];
        var (home, away) = (((ParticipantSlot)semifinal.Home).ParticipantId, ((ParticipantSlot)semifinal.Away).ParticipantId);

        var resolved = Resolve(draw, [ScoreMatch(semifinal.Id, firstIsHome: true, 2, 2, (3, 4))], Goals);

        Assert.Equal(MatchSide.Away, Match(resolved, semifinal.Id).Result!.WinnerSide);
        Assert.Equal(away, Match(resolved, semifinal.Id).WinnerParticipantId);
        Assert.Equal(home, Match(resolved, semifinal.Id).LoserParticipantId);
        Assert.Equal(away, Match(resolved, semifinal.WinnerAdvancesTo!).HomeParticipantId);
    }

    [Fact]
    public void Resolve_GoalsKnockout_ADrawIsRejected()
    {
        var draw = Generate(SingleElimination(Participants(4, i => i)));
        var semifinal = Knockout(draw).Rounds[0].Matches[0];
        var level = new MatchResult(semifinal.Id, MatchStatus.Completed) { Goals = new GoalScore(1, 1) };

        Assert.Equal("draws.results.penalties_required", DrawProgression.Resolve(draw, [level], Goals).Error.Code);
        Assert.Equal(
            "draws.results.penalties_required",
            DrawProgression.CanRecordResult(Resolve(draw, [], Goals), semifinal.Id, level).Error.Code);
    }

    [Fact]
    public void Resolve_GoalsRoundRobin_AllowsADraw()
    {
        var draw = Generate(RoundRobin(Participants(3, i => i)));
        var match = RoundRobinPhase(draw).Matches.First(m => !m.IsBye);
        var level = new MatchResult(match.Id, MatchStatus.Completed) { Goals = new GoalScore(2, 2) };

        var resolved = Resolve(draw, [level], Goals);

        Assert.True(DrawProgression.CanRecordResult(Resolve(draw, [], Goals), match.Id, level).IsSuccess);
        Assert.All(
            resolved.FindStandings("RR")!.Rows.Where(row => row.Played == 1),
            row => Assert.Equal((0, 1, 0, 1, 2, 2), (row.Won, row.Drawn, row.Lost, row.Points, row.GoalsFor, row.GoalsAgainst)));
    }

    [Fact]
    public void CanRecordResult_GoalsGroupLockedByTheFinal_ComparesGoalsAndPenalties()
    {
        var draw = SingleGroup(3);
        var group = new[] { Score(draw, "p1", "p2", 1, 1), Score(draw, "p1", "p3", 2, 0), Score(draw, "p2", "p3", 0, 0) };
        var final = new MatchResult("KO-R1-M1", MatchStatus.InProgress) { Goals = new GoalScore(0, 0) };
        var resolved = Resolve(draw, [.. group, final], Goals);
        var first = group[0];

        Assert.Equal(
            "draws.results.locked_by_next_match",
            DrawProgression.CanRecordResult(resolved, first.MatchId, first with { Goals = new GoalScore(2, 2) }).Error.Code);
        Assert.True(DrawProgression.CanRecordResult(resolved, first.MatchId, first with { CourtName = "Central" }).IsSuccess);
    }

    // Statistics

    [Fact]
    public void Statistics_GoalsDraw_CountEveryDecidedMatchOfEveryPhase_OrderedByPoints()
    {
        var draw = SingleGroup(3);
        var group = new[] { Score(draw, "p1", "p2", 3, 1), Score(draw, "p1", "p3", 1, 1), Walkover(draw, "p2", "p3") };
        var final = ScoreMatch("KO-R1-M1", firstIsHome: true, 2, 2, (4, 5));

        var resolved = Resolve(draw, [.. group, final], Goals);

        Assert.Equal(("p1", "p2"), (Match(resolved, "KO-R1-M1").HomeParticipantId, Match(resolved, "KO-R1-M1").AwayParticipantId));
        Assert.Equal(
            [
                new StandingRow("p2", 1, 3, 2, 1, 0, 0, 0, 0, Drawn: 0, GoalsFor: 6, GoalsAgainst: 5, Points: 6),
                new StandingRow("p1", 2, 3, 1, 1, 0, 0, 0, 0, Drawn: 1, GoalsFor: 6, GoalsAgainst: 4, Points: 4),
                new StandingRow("p3", 3, 2, 0, 1, 0, 0, 0, 0, Drawn: 1, GoalsFor: 1, GoalsAgainst: 4, Points: 1),
            ],
            resolved.Statistics);
    }

    [Fact]
    public void Statistics_SetsKnockout_ListOnlyParticipantsWithADecidedMatch_InDisplayOrderWhenTied()
    {
        var draw = Generate(SingleElimination(Participants(4, i => i)));
        var semifinals = Knockout(draw).Rounds[0].Matches;
        var inProgress = new MatchResult(semifinals[1].Id, MatchStatus.InProgress, [S(3, 2)]);

        Assert.Empty(Resolve(draw, []).Statistics);

        var resolved = Resolve(draw, [Win(semifinals[0].Id, MatchSide.Away, (6, 4), (6, 3)), inProgress]);

        var winner = ((ParticipantSlot)semifinals[0].Away).ParticipantId;
        var loser = ((ParticipantSlot)semifinals[0].Home).ParticipantId;
        Assert.Equal(
            [new StandingRow(winner, 1, 1, 1, 0, 2, 0, 12, 7), new StandingRow(loser, 2, 1, 0, 1, 0, 2, 7, 12)],
            resolved.Statistics);
    }

    [Fact]
    public void Statistics_SetsDraw_IgnoreHeadToHead_AndBreakFullTiesByDisplayOrder()
    {
        // Every win is 6-4 6-3: p2 and p3 tie on two wins (p3 won their match), p1 and p4 on one (p4 won theirs).
        var draw = SingleGroup(4);
        var resolved = Resolve(draw, [
            Beat(draw, "p3", "p2"), Beat(draw, "p2", "p4"), Beat(draw, "p2", "p1"),
            Beat(draw, "p3", "p4"), Beat(draw, "p1", "p3"), Beat(draw, "p4", "p1"),
        ]);

        Assert.Equal(["p3", "p2", "p4", "p1"], resolved.FindStandings("G", "A")!.Rows.Select(row => row.ParticipantId));
        Assert.Equal(["p2", "p3", "p1", "p4"], resolved.Statistics.Select(row => row.ParticipantId));
        Assert.Equal([1, 2, 3, 4], resolved.Statistics.Select(row => row.Position));
    }
}
