namespace ZonarHub.Infrastructure.Persistence.Relational.Rows;

/// <summary>
/// Row of <c>user_organization_assignments</c>: an organization assigned to a user.
/// </summary>
public sealed class UserOrganizationAssignmentRow
{
    public Guid UserId { get; set; }

    public Guid OrganizationId { get; set; }

    public int SortOrder { get; set; }

    public DateTime CreatedAtUtc { get; set; }
}
