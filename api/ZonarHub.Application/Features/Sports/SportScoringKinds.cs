using ZonarHub.Application.Features.TournamentDraws;
using ZonarHub.Domain.Common;
using ZonarHub.Domain.Draws.Results;
using ZonarHub.Domain.Sports;

namespace ZonarHub.Application.Features.Sports;

/// <summary>The sport's <c>scoringKind</c> on the wire: <c>sets</c> or <c>goals</c> (<see cref="DrawWireNames"/>).</summary>
internal static class SportScoringKinds
{
    /// <summary>
    /// The kind named by <paramref name="name"/> (exact, lowercase); <c>null</c> when absent; any other value is
    /// <see cref="SportErrors.InvalidScoringKind"/>.
    /// </summary>
    public static Result<ScoringKind?> Parse(string? name)
    {
        if (name is null)
            return Result.Success<ScoringKind?>(null);

        return DrawWireNames.TryParse(name, out ScoringKind kind)
            ? Result.Success<ScoringKind?>(kind)
            : Result.Failure<ScoringKind?>(SportErrors.InvalidScoringKind);
    }
}
