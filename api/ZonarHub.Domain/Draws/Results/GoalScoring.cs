namespace ZonarHub.Domain.Draws.Results;

/// <summary>
/// The winner of a goals result (<see cref="ScoringKind.Goals"/>): the side with more goals, or with more penalties
/// when the goals are level; a level score without penalties is a draw.
/// </summary>
public static class GoalScoring
{
    /// <summary>Most goals (or penalties) a side may score in one match.</summary>
    public const int MaxGoals = 99;

    /// <summary>
    /// The result with <see cref="MatchResult.WinnerSide"/> taken from its score when it is a completed goals result sent
    /// without a winner; any other result is returned unchanged, so a sent winner is checked (not replaced) by
    /// <see cref="MatchResultValidator"/>.
    /// </summary>
    public static MatchResult WithDerivedWinner(MatchResult result, ScoringRules rules)
    {
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(rules);

        if (rules.Kind != ScoringKind.Goals
            || result is not { Status: MatchStatus.Completed, WinnerSide: null, Goals: { } goals })
            return result;

        return Winner(goals, result.Penalties) is { } winner ? result with { WinnerSide = winner } : result;
    }

    /// <summary>The side ahead on goals, else on penalties; <c>null</c> when level (a draw or level penalties).</summary>
    internal static MatchSide? Winner(GoalScore goals, GoalScore? penalties) =>
        Ahead(goals) ?? (penalties is null ? null : Ahead(penalties));

    /// <summary>Both sides between 0 and <see cref="MaxGoals"/>; a missing score is valid.</summary>
    internal static bool IsValid(GoalScore? score) =>
        score is null || (score.Home is >= 0 and <= MaxGoals && score.Away is >= 0 and <= MaxGoals);

    private static MatchSide? Ahead(GoalScore score) =>
        score.Home > score.Away ? MatchSide.Home
        : score.Away > score.Home ? MatchSide.Away
        : null;
}
