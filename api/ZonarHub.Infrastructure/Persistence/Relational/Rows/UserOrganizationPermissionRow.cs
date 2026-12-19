namespace ZonarHub.Infrastructure.Persistence.Relational.Rows;

/// <summary>
/// Row of <c>user_organization_permissions</c>: a tool granted to a user in an organization.
/// </summary>
public sealed class UserOrganizationPermissionRow
{
    public Guid UserId { get; set; }

    public Guid OrganizationId { get; set; }

    public string ToolKey { get; set; } = string.Empty;

    public DateTime CreatedAtUtc { get; set; }

    public DateTime UpdatedAtUtc { get; set; }
}
