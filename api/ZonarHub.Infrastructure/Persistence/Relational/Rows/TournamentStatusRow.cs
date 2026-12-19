namespace ZonarHub.Infrastructure.Persistence.Relational.Rows;

/// <summary>
/// Row of <c>tournament_statuses</c>: a tournament status of the fixed catalog.
/// </summary>
public sealed class TournamentStatusRow
{
    public Guid Id { get; set; }

    public string Key { get; set; } = string.Empty;

    public string NameEs { get; set; } = string.Empty;

    public string NameEn { get; set; } = string.Empty;

    public string NamePt { get; set; } = string.Empty;

    public string? DescriptionEs { get; set; }

    public string? DescriptionEn { get; set; }

    public string? DescriptionPt { get; set; }

    public int SortOrder { get; set; }

    public bool IsActive { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    public DateTime UpdatedAtUtc { get; set; }
}
