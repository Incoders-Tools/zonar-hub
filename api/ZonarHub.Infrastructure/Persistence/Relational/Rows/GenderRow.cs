namespace ZonarHub.Infrastructure.Persistence.Relational.Rows;

/// <summary>
/// Row of <c>genders</c>: a gender of the fixed catalog.
/// </summary>
public sealed class GenderRow
{
    public Guid Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public string Key { get; set; } = string.Empty;

    public bool IsActive { get; set; }

    public int SortOrder { get; set; }

    /// <summary>Players may have this gender.</summary>
    public bool AppliesToPlayers { get; set; }

    /// <summary>Tournaments may require this gender.</summary>
    public bool AppliesToTournaments { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    public DateTime UpdatedAtUtc { get; set; }
}
