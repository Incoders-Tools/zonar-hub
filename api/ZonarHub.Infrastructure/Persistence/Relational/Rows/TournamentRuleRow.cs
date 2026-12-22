namespace ZonarHub.Infrastructure.Persistence.Relational.Rows;

/// <summary>
/// Row of <c>tournament_rules</c>: a named tournament rule set.
/// </summary>
public sealed class TournamentRuleRow
{
    public Guid Id { get; set; }

    /// <summary>
    /// Fallback name, shown when the rule set has no name in the reader's locale.
    /// </summary>
    public string Name { get; set; } = string.Empty;

    public string? NameEs { get; set; }

    public string? NameEn { get; set; }

    public string? NamePt { get; set; }

    public string? DescriptionEs { get; set; }

    public string? DescriptionEn { get; set; }

    public string? DescriptionPt { get; set; }

    public int SortOrder { get; set; }

    public bool IsActive { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    public DateTime UpdatedAtUtc { get; set; }
}
