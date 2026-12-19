namespace ZonarHub.Infrastructure.Persistence.Relational.Rows;

/// <summary>
/// Row of <c>system_tools</c>: a tool of the permission catalog.
/// </summary>
public sealed class SystemToolRow
{
    public string Id { get; set; } = string.Empty;

    public string Key { get; set; } = string.Empty;

    public string ModuleId { get; set; } = string.Empty;

    public string LabelKey { get; set; } = string.Empty;

    public string? Route { get; set; }

    public int SortOrder { get; set; }

    public bool IsSystemAdminOnly { get; set; }

    public bool IsActive { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    public DateTime UpdatedAtUtc { get; set; }
}
