namespace ZonarHub.Infrastructure.Persistence.Relational.Rows;

/// <summary>
/// Row of <c>tournament_rules</c>: a named tournament rule set.
/// </summary>
public sealed class TournamentRuleRow
{
    public Guid Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public string? DescriptionEs { get; set; }

    public string? DescriptionEn { get; set; }

    public string? DescriptionPt { get; set; }

    public int SortOrder { get; set; }

    public bool IsActive { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    public DateTime UpdatedAtUtc { get; set; }
}
