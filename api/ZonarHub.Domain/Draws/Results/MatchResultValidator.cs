using ZonarHub.Domain.Common;

namespace ZonarHub.Domain.Draws.Results;

/// <summary>
/// Validates a <see cref="MatchResult"/> against <see cref="ScoringRules"/> (set shapes: <see cref="SetScoring"/>).
/// </summary>
/// <remarks>
/// Sets draws (<see cref="ScoringKind.Sets"/>) carry no goals or penalties
/// (<see cref="MatchResultErrors.GoalsNotAllowed"/>, <see cref="MatchResultErrors.PenaltiesNotAllowed"/>), then:
/// <list type="bullet">
/// <item><see cref="MatchStatus.Scheduled"/>: no sets and no winner.</item>
/// <item><see cref="MatchStatus.InProgress"/>: no winner; finished sets valid, the last set may be partial, and no
/// side has won the match yet.</item>
/// <item><see cref="MatchStatus.Completed"/>: a winner; only finished sets, ending exactly when one side wins
/// <see cref="ScoringRules.SetsToWin"/> sets, and that side is the winner.</item>
/// <item><see cref="MatchStatus.Walkover"/>: a winner and no sets.</item>
/// <item><see cref="MatchStatus.Retired"/>: a winner and a score as in progress (possibly empty).</item>
/// <item>Times: the finish is not before the start when both are given.</item>
/// </list>
/// Sets beyond <see cref="ScoringRules.BestOf"/>, or after one side already won the match, are
/// <see cref="MatchResultErrors.TooManySets"/>.
/// <para>
/// Goals draws (<see cref="ScoringKind.Goals"/>) carry no sets (<see cref="MatchResultErrors.InvalidSet"/>, or the
/// status's own sets error for scheduled and walkover) and goals and penalties of 0 to <see cref="GoalScoring.MaxGoals"/>
/// a side (<see cref="MatchResultErrors.InvalidGoals"/>):
/// <list type="bullet">
/// <item><see cref="MatchStatus.Scheduled"/> and <see cref="MatchStatus.InProgress"/>: optional goals (the live score),
/// no penalties and no winner.</item>
/// <item><see cref="MatchStatus.Completed"/>: goals required. A side ahead on goals is the winner (no penalties). Level
/// goals are a draw where <c>drawAllowed</c> (group and round-robin matches: no penalties, no winner); elsewhere
/// (knockout) penalties are required, not level, and their leader is the winner. A sent winner must be that side
/// (<see cref="MatchResultErrors.WinnerMismatch"/>); <see cref="GoalScoring.WithDerivedWinner"/> fills an omitted one.</item>
/// <item><see cref="MatchStatus.Walkover"/>: a winner, no goals and no penalties (it counts as 3-0).</item>
/// <item><see cref="MatchStatus.Retired"/> (abandoned): a winner, optional goals (the score at the stop), no
/// penalties.</item>
/// </list>
/// </para>
/// </remarks>
public static class MatchResultValidator
{
    /// <param name="result">Result to check.</param>
    /// <param name="rules">Scoring rules of the draw.</param>
    /// <param name="drawAllowed">
    /// The match may end level without a winner: a group or round-robin match of a goals draw. Ignored for sets.
    /// </param>
    public static Result Validate(MatchResult result, ScoringRules rules, bool drawAllowed = false)
    {
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(rules);

        if (!Enum.IsDefined(result.Status))
            return Result.Failure(MatchResultErrors.InvalidStatus);

        if (result.WinnerSide is { } side && !Enum.IsDefined(side))
            return Result.Failure(MatchResultErrors.InvalidWinnerSide);

        var status = rules.Kind == ScoringKind.Goals
            ? GoalsResult(result, drawAllowed)
            : SetsResult(result, rules);

        if (status.IsFailure)
            return status;

        return result is { StartedAtUtc: { } started, FinishedAtUtc: { } finished } && finished < started
            ? Result.Failure(MatchResultErrors.InvalidTimes)
            : Result.Success();
    }

    /// <summary>The side that won the match with these set counts, or <c>null</c> when nobody has won it yet.</summary>
    internal static MatchSide? Winner(int homeSets, int awaySets, ScoringRules rules) =>
        homeSets == rules.SetsToWin ? MatchSide.Home
        : awaySets == rules.SetsToWin ? MatchSide.Away
        : null;

    private static Result SetsResult(MatchResult result, ScoringRules rules)
    {
        if (result.Goals is not null)
            return Result.Failure(MatchResultErrors.GoalsNotAllowed);

        if (result.Penalties is not null)
            return Result.Failure(MatchResultErrors.PenaltiesNotAllowed);

        return result.Status switch
        {
            MatchStatus.Scheduled => Scheduled(result),
            MatchStatus.Completed => Completed(result, rules),
            MatchStatus.Walkover => Walkover(result),
            _ => Unfinished(result, rules, winnerRequired: result.Status == MatchStatus.Retired),
        };
    }

    private static Result GoalsResult(MatchResult result, bool drawAllowed)
    {
        var shape = result.Status switch
        {
            MatchStatus.Scheduled => Scheduled(result),
            MatchStatus.Walkover => Walkover(result),
            MatchStatus.InProgress when result.WinnerSide is not null => Result.Failure(MatchResultErrors.WinnerNotAllowed),
            MatchStatus.Retired when result.WinnerSide is null => Result.Failure(MatchResultErrors.WinnerRequired),
            _ => result.Sets.Count > 0 ? Result.Failure(MatchResultErrors.InvalidSet) : Result.Success(),
        };

        if (shape.IsFailure)
            return shape;

        if (result.Status == MatchStatus.Walkover && result.Goals is not null)
            return Result.Failure(MatchResultErrors.GoalsNotAllowed);

        if (result.Status != MatchStatus.Completed && result.Penalties is not null)
            return Result.Failure(MatchResultErrors.PenaltiesNotAllowed);

        if (!GoalScoring.IsValid(result.Goals) || !GoalScoring.IsValid(result.Penalties))
            return Result.Failure(MatchResultErrors.InvalidGoals);

        return result.Status == MatchStatus.Completed ? CompletedGoals(result, drawAllowed) : Result.Success();
    }

    private static Result CompletedGoals(MatchResult result, bool drawAllowed)
    {
        if (result.Goals is not { } goals)
            return Result.Failure(MatchResultErrors.GoalsRequired);

        var level = goals.Home == goals.Away;
        if (level && drawAllowed)
        {
            if (result.Penalties is not null)
                return Result.Failure(MatchResultErrors.PenaltiesNotAllowed);

            return result.WinnerSide is null ? Result.Success() : Result.Failure(MatchResultErrors.WinnerMismatch);
        }

        if (!level && result.Penalties is not null)
            return Result.Failure(MatchResultErrors.PenaltiesNotAllowed);

        if (level && result.Penalties is null)
            return Result.Failure(MatchResultErrors.PenaltiesRequired);

        if (GoalScoring.Winner(goals, result.Penalties) is not { } winner)
            return Result.Failure(MatchResultErrors.InvalidGoals);

        if (result.WinnerSide is null)
            return Result.Failure(MatchResultErrors.WinnerRequired);

        return result.WinnerSide == winner ? Result.Success() : Result.Failure(MatchResultErrors.WinnerMismatch);
    }

    private static Result Scheduled(MatchResult result)
    {
        if (result.WinnerSide is not null)
            return Result.Failure(MatchResultErrors.WinnerNotAllowed);

        return result.Sets.Count > 0 ? Result.Failure(MatchResultErrors.SetsNotAllowedForScheduled) : Result.Success();
    }

    private static Result Walkover(MatchResult result)
    {
        if (result.WinnerSide is null)
            return Result.Failure(MatchResultErrors.WinnerRequired);

        return result.Sets.Count > 0 ? Result.Failure(MatchResultErrors.SetsNotAllowedForWalkover) : Result.Success();
    }

    private static Result Completed(MatchResult result, ScoringRules rules)
    {
        if (result.WinnerSide is null)
            return Result.Failure(MatchResultErrors.WinnerRequired);

        var score = ReadSets(result.Sets, rules, allowPartialLastSet: false);
        if (score.IsFailure)
            return Result.Failure(score.Error);

        var winner = Winner(score.Value.Home, score.Value.Away, rules);
        if (winner is null)
            return Result.Failure(MatchResultErrors.IncompleteScore);

        return winner == result.WinnerSide ? Result.Success() : Result.Failure(MatchResultErrors.WinnerMismatch);
    }

    /// <summary>In progress (no winner) or retired (winner required): a partial score nobody has won yet.</summary>
    private static Result Unfinished(MatchResult result, ScoringRules rules, bool winnerRequired)
    {
        if (winnerRequired && result.WinnerSide is null)
            return Result.Failure(MatchResultErrors.WinnerRequired);

        if (!winnerRequired && result.WinnerSide is not null)
            return Result.Failure(MatchResultErrors.WinnerNotAllowed);

        var score = ReadSets(result.Sets, rules, allowPartialLastSet: true);
        if (score.IsFailure)
            return Result.Failure(score.Error);

        return Winner(score.Value.Home, score.Value.Away, rules) is null
            ? Result.Success()
            : Result.Failure(MatchResultErrors.ScoreDecided);
    }

    private static Result<(int Home, int Away)> ReadSets(
        IReadOnlyList<SetScore> sets,
        ScoringRules rules,
        bool allowPartialLastSet)
    {
        if (sets.Count > rules.BestOf)
            return Result.Failure<(int, int)>(MatchResultErrors.TooManySets);

        var (home, away) = (0, 0);
        for (var index = 0; index < sets.Count; index++)
        {
            if (Winner(home, away, rules) is not null)
                return Result.Failure<(int, int)>(MatchResultErrors.TooManySets);

            var superTiebreak = rules.IsSuperTiebreak(index);
            var outcome = SetScoring.Read(sets[index], superTiebreak);
            var partialAllowed = allowPartialLastSet && index == sets.Count - 1;

            if (outcome == SetOutcome.Invalid || (outcome == SetOutcome.Partial && !partialAllowed))
            {
                return Result.Failure<(int, int)>(
                    superTiebreak ? MatchResultErrors.InvalidSuperTiebreak : MatchResultErrors.InvalidSet);
            }

            if (outcome == SetOutcome.HomeWon)
                home++;
            else if (outcome == SetOutcome.AwayWon)
                away++;
        }

        return Result.Success((home, away));
    }
}
