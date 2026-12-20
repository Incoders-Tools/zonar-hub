namespace ZonarHub.Infrastructure.Persistence.Relational.Rows;

/// <summary>
/// Row of <c>sports</c>: a sport of the fixed global catalog.
/// </summary>
public sealed class SportRow
{
    public Guid Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public string Key { get; set; } = string.Empty;

    public string Icon { get; set; } = string.Empty;

    public string IconSource { get; set; } = string.Empty;

    public List<Guid> ModalityIds { get; set; } = [];

    public int SortOrder { get; set; }

    public bool IsActive { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    public DateTime UpdatedAtUtc { get; set; }
}
