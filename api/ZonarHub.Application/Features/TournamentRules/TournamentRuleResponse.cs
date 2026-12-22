namespace ZonarHub.Application.Features.TournamentRules;

/// <summary>
/// A tournament rule set. <c>Name</c> is the fallback shown when the reader's locale has no localized name.
/// </summary>
public sealed record TournamentRuleResponse(
    Guid Id,
    string Name,
    string? NameEs,
    string? NameEn,
    string? NamePt,
    string? DescriptionEs,
    string? DescriptionEn,
    string? DescriptionPt,
    int SortOrder,
    bool IsActive,
    DateTime CreatedAt,
    DateTime UpdatedAt);
