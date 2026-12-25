namespace ZonarHub.Application.Features.OrganizationSports;

/// <param name="ScoringKind">How the sport's matches are scored by default: <c>sets</c> or <c>goals</c>.</param>
public sealed record OrganizationSportEntry(
    Guid SportId,
    string Name,
    string Key,
    string Icon,
    string IconSource,
    int SortOrder,
    bool IsEnabled,
    string ScoringKind);

public sealed record OrganizationSportsResponse(IReadOnlyList<OrganizationSportEntry> Items);
