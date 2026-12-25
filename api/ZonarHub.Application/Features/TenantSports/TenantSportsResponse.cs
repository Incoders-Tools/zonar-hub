namespace ZonarHub.Application.Features.TenantSports;

/// <param name="ScoringKind">How the sport's matches are scored by default: <c>sets</c> or <c>goals</c>.</param>
public sealed record TenantSportEntry(
    Guid SportId,
    string Name,
    string Key,
    string Icon,
    string IconSource,
    int SortOrder,
    bool IsEnabled,
    string ScoringKind);

public sealed record TenantSportsResponse(IReadOnlyList<TenantSportEntry> Items);
