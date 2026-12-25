using ZonarHub.Application.Features.TournamentDraws;
using ZonarHub.Domain.Sports;

namespace ZonarHub.Application.Features.Sports;

/// <param name="ScoringKind">How the sport's matches are scored by default: <c>sets</c> or <c>goals</c>.</param>
public sealed record SportResponse(
    Guid Id,
    string Name,
    string Key,
    string Icon,
    string IconSource,
    IReadOnlyList<Guid> ModalityIds,
    bool IsActive,
    int SortOrder,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    string ScoringKind)
{
    public static SportResponse FromDomain(Sport sport) =>
        new(
            sport.Id.Value,
            sport.Name,
            sport.Key,
            sport.Icon,
            sport.IconSource.ToString().ToLowerInvariant(),
            sport.ModalityIds,
            sport.IsActive,
            sport.SortOrder,
            sport.CreatedAtUtc,
            sport.UpdatedAtUtc,
            sport.ScoringKind.ToWireName());
}
