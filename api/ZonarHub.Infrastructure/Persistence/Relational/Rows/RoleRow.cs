namespace ZonarHub.Infrastructure.Persistence.Relational.Rows;

/// <summary>
/// Row of <c>roles</c>: a role of the canonical roles catalog.
/// </summary>
public sealed class RoleRow
{
    public string Id { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public bool IsActive { get; set; }

    public bool IsSystem { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    public DateTime UpdatedAtUtc { get; set; }
}
