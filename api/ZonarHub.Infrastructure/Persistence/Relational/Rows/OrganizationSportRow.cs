namespace ZonarHub.Infrastructure.Persistence.Relational.Rows;

/// <summary>
/// Row of <c>organization_sports</c>: a sport enabled for an organization.
/// </summary>
public sealed class OrganizationSportRow
{
    public Guid OrganizationId { get; set; }

    public Guid SportId { get; set; }

    public DateTime CreatedAtUtc { get; set; }
}
