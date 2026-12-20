namespace ZonarHub.Infrastructure.Persistence.Relational.Rows;

/// <summary>
/// Row of <c>system_modules</c>: a module of the permission catalog.
/// </summary>
public sealed class SystemModuleRow
{
    public string Id { get; set; } = string.Empty;

    public string Key { get; set; } = string.Empty;

    public string LabelKey { get; set; } = string.Empty;

    public int SortOrder { get; set; }

    public bool IsActive { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    public DateTime UpdatedAtUtc { get; set; }
}
