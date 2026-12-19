namespace ZonarHub.Infrastructure.Persistence.Relational.Rows;

/// <summary>
/// Row of <c>tournament_modalities</c>: a tournament modality of the fixed catalog.
/// </summary>
public sealed class TournamentModalityRow
{
    public Guid Id { get; set; }

    public string NameEs { get; set; } = string.Empty;

    public string NameEn { get; set; } = string.Empty;

    public string NamePt { get; set; } = string.Empty;

    public string Key { get; set; } = string.Empty;

    public int SortOrder { get; set; }

    public bool IsActive { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    public DateTime UpdatedAtUtc { get; set; }
}
