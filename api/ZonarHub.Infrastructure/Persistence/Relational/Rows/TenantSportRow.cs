namespace ZonarHub.Infrastructure.Persistence.Relational.Rows;

/// <summary>
/// Row of <c>tenant_sports</c>: a sport enabled for a tenant.
/// </summary>
public sealed class TenantSportRow
{
    public Guid TenantId { get; set; }

    public Guid SportId { get; set; }

    public DateTime CreatedAtUtc { get; set; }
}
