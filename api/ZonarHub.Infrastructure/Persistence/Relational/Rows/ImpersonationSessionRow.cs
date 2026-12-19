namespace ZonarHub.Infrastructure.Persistence.Relational.Rows;

/// <summary>
/// Row of <c>impersonation_sessions</c>: an impersonation session started by a system administrator.
/// </summary>
public sealed class ImpersonationSessionRow
{
    public Guid Id { get; set; }

    public Guid RealUserId { get; set; }

    public Guid TargetUserId { get; set; }

    public DateTime StartedAt { get; set; }

    public DateTime ExpiresAt { get; set; }

    public DateTime? RevokedAt { get; set; }

    public Guid TenantId { get; set; }

    public string? Reason { get; set; }
}
