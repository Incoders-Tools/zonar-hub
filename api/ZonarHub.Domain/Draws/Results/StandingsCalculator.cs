namespace ZonarHub.Domain.Draws.Results;

/// <summary>
/// Ranks the participants of a group or round robin over its decided matches, and of the whole draw for its statistics.
/// </summary>
/// <remarks>
/// Sets (<see cref="ScoringKind.Sets"/>): a completed match counts its finished sets and every game; a super tie-break
/// deciding set counts as one set and one game for its winner (its points are not games). A retired match is won by its
/// winner side and counts the sets finished and the games recorded before the retirement (a partial super tie-break adds
/// nothing). A walkover counts as won in straight sets at 6-0 each: 2-0 sets and 12-0 games when best of 3. Order:
/// matches won, then set difference, then game difference.
/// <para>
/// Goals (<see cref="ScoringKind.Goals"/>): a win is 3 points, a draw 1 and a loss 0; a completed or abandoned match
/// counts its recorded goals (none for an abandoned match without a score), a walkover counts 3-0 for its winner, and a
/// knockout match decided on penalties is a win for its winner with the goals as played. Order: points, then goal
/// difference, then goals for.
/// </para>
/// <para>
/// Then, in standings only, when exactly two participants are still tied, their head-to-head wins; then the original
/// order (group distribution order, the round-robin seed order, or the draw's participant order for the statistics).
/// </para>
/// </remarks>
internal static class StandingsCalculator
{
    private const int WalkoverGamesPerSet = 6;
    private const int WalkoverGoals = 3;
    private const int PointsPerWin = 3;
    private const int PointsPerDraw = 1;

    public static Standings Compute(
        string phaseId,
        string? groupId,
        IReadOnlyList<string> participantOrder,
        IReadOnlyList<ResolvedMatch> matches,
        ScoringRules rules)
    {
        var rows = Rank(participantOrder, matches, rules, breakTiesByHeadToHead: true);
        return new Standings(phaseId, groupId, rows, matches.All(match => match.Result is { IsDecided: true }));
    }

    /// <summary>Rows of the participants with a decided match among <paramref name="matches"/>, ranked without head-to-head.</summary>
    public static IReadOnlyList<StandingRow> Statistics(
        IReadOnlyList<string> participantOrder,
        IReadOnlyList<ResolvedMatch> matches,
        ScoringRules rules) =>
        Rank(participantOrder, matches, rules, breakTiesByHeadToHead: false)
            .Where(row => row.Played > 0)
            .Select((row, index) => row with { Position = index + 1 })
            .ToList()
            .AsReadOnly();

    private static IReadOnlyList<StandingRow> Rank(
        IReadOnlyList<string> participantOrder,
        IReadOnlyList<ResolvedMatch> matches,
        ScoringRules rules,
        bool breakTiesByHeadToHead)
    {
        var goals = rules.Kind == ScoringKind.Goals;
        var tallies = participantOrder
            .Select((participantId, index) => new Tally(participantId, index))
            .ToDictionary(tally => tally.ParticipantId, StringComparer.Ordinal);
        var headToHead = new Dictionary<(string Winner, string Loser), int>();

        foreach (var match in matches)
        {
            if (match is not { Result: { IsDecided: true } result, HomeParticipantId: { } homeId, AwayParticipantId: { } awayId })
                continue;

            var score = goals ? GoalsScore(result) : SetsScore(result, rules);
            if (match.WinnerParticipantId is not { } winnerId)
            {
                // A goals draw: decided without a winner.
                tallies[homeId].Add(Outcome.Drawn, score);
                tallies[awayId].Add(Outcome.Drawn, score.Swapped());
                continue;
            }

            var loserId = match.LoserParticipantId!;
            var winnerIsHome = result.WinnerSide == MatchSide.Home;
            tallies[winnerId].Add(Outcome.Won, winnerIsHome ? score : score.Swapped());
            tallies[loserId].Add(Outcome.Lost, winnerIsHome ? score.Swapped() : score);
            headToHead[(winnerId, loserId)] = headToHead.GetValueOrDefault((winnerId, loserId)) + 1;
        }

        Func<Tally, int>[] keys = goals
            ? [tally => tally.Points, tally => tally.GoalsFor - tally.GoalsAgainst, tally => tally.GoalsFor]
            : [tally => tally.Won, tally => tally.SetsFor - tally.SetsAgainst, tally => tally.GamesFor - tally.GamesAgainst];

        var ordered = tallies.Values
            .OrderByDescending(keys[0])
            .ThenByDescending(keys[1])
            .ThenByDescending(keys[2])
            .ThenBy(tally => tally.Index)
            .ToList();
        if (breakTiesByHeadToHead)
            BreakTwoWayTiesByHeadToHead(ordered, headToHead, (first, second) => keys.All(key => key(first) == key(second)));

        return ordered
            .Select((tally, index) => new StandingRow(
                tally.ParticipantId,
                index + 1,
                tally.Played,
                tally.Won,
                tally.Played - tally.Won - tally.Drawn,
                tally.SetsFor,
                tally.SetsAgainst,
                tally.GamesFor,
                tally.GamesAgainst,
                tally.Drawn,
                tally.GoalsFor,
                tally.GoalsAgainst,
                goals ? tally.Points : 0))
            .ToList()
            .AsReadOnly();
    }

    /// <summary>Sets and games of a decided result from the home side's point of view.</summary>
    private static SideScore SetsScore(MatchResult result, ScoringRules rules)
    {
        if (result.Status == MatchStatus.Walkover)
        {
            var sets = rules.SetsToWin;
            var walkover = new SideScore(sets, 0, sets * WalkoverGamesPerSet, 0, 0, 0);
            return result.WinnerSide == MatchSide.Home ? walkover : walkover.Swapped();
        }

        var score = new SideScore(0, 0, 0, 0, 0, 0);
        for (var index = 0; index < result.Sets.Count; index++)
        {
            var set = result.Sets[index];
            var superTiebreak = rules.IsSuperTiebreak(index);
            var outcome = SetScoring.Read(set, superTiebreak);
            var (homeWon, awayWon) = (outcome == SetOutcome.HomeWon ? 1 : 0, outcome == SetOutcome.AwayWon ? 1 : 0);

            score = superTiebreak
                ? score.Plus(homeWon, awayWon, homeWon, awayWon)
                : score.Plus(homeWon, awayWon, set.Home, set.Away);
        }

        return score;
    }

    /// <summary>Goals of a decided result from the home side's point of view.</summary>
    private static SideScore GoalsScore(MatchResult result)
    {
        if (result.Status == MatchStatus.Walkover)
        {
            var walkover = new SideScore(0, 0, 0, 0, WalkoverGoals, 0);
            return result.WinnerSide == MatchSide.Home ? walkover : walkover.Swapped();
        }

        return new SideScore(0, 0, 0, 0, result.Goals?.Home ?? 0, result.Goals?.Away ?? 0);
    }

    private static void BreakTwoWayTiesByHeadToHead(
        List<Tally> ordered,
        IReadOnlyDictionary<(string, string), int> headToHead,
        Func<Tally, Tally, bool> ties)
    {
        for (var start = 0; start < ordered.Count;)
        {
            var end = start;
            while (end + 1 < ordered.Count && ties(ordered[end + 1], ordered[start]))
                end++;

            if (end == start + 1)
            {
                var (first, second) = (ordered[start], ordered[end]);
                if (headToHead.GetValueOrDefault((second.ParticipantId, first.ParticipantId))
                    > headToHead.GetValueOrDefault((first.ParticipantId, second.ParticipantId)))
                {
                    (ordered[start], ordered[end]) = (second, first);
                }
            }

            start = end + 1;
        }
    }

    private enum Outcome
    {
        Won,
        Drawn,
        Lost,
    }

    private readonly record struct SideScore(int SetsFor, int SetsAgainst, int GamesFor, int GamesAgainst, int GoalsFor, int GoalsAgainst)
    {
        public SideScore Swapped() => new(SetsAgainst, SetsFor, GamesAgainst, GamesFor, GoalsAgainst, GoalsFor);

        public SideScore Plus(int setsFor, int setsAgainst, int gamesFor, int gamesAgainst) =>
            this with
            {
                SetsFor = SetsFor + setsFor,
                SetsAgainst = SetsAgainst + setsAgainst,
                GamesFor = GamesFor + gamesFor,
                GamesAgainst = GamesAgainst + gamesAgainst,
            };
    }

    private sealed class Tally(string participantId, int index)
    {
        public string ParticipantId { get; } = participantId;

        public int Index { get; } = index;

        public int Played { get; private set; }

        public int Won { get; private set; }

        public int Drawn { get; private set; }

        public int SetsFor { get; private set; }

        public int SetsAgainst { get; private set; }

        public int GamesFor { get; private set; }

        public int GamesAgainst { get; private set; }

        public int GoalsFor { get; private set; }

        public int GoalsAgainst { get; private set; }

        public int Points => Won * PointsPerWin + Drawn * PointsPerDraw;

        public void Add(Outcome outcome, SideScore score)
        {
            Played++;
            Won += outcome == Outcome.Won ? 1 : 0;
            Drawn += outcome == Outcome.Drawn ? 1 : 0;
            SetsFor += score.SetsFor;
            SetsAgainst += score.SetsAgainst;
            GamesFor += score.GamesFor;
            GamesAgainst += score.GamesAgainst;
            GoalsFor += score.GoalsFor;
            GoalsAgainst += score.GoalsAgainst;
        }
    }
}
