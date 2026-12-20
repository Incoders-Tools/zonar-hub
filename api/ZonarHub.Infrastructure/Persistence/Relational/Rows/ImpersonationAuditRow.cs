namespace ZonarHub.Infrastructure.Persistence.Relational.Rows;

/// <summary>
/// Row of <c>impersonation_audit</c>: an append-only audit entry of an impersonation session.
/// </summary>
public sealed class ImpersonationAuditRow
{
    public Guid Id { get; set; }

    public Guid SessionId { get; set; }

    public Guid RealUserId { get; set; }

    public Guid EffectiveUserId { get; set; }

    public string Method { get; set; } = string.Empty;

    public string Path { get; set; } = string.Empty;

    public int? Status { get; set; }

    public string? Ip { get; set; }

    public string? UserAgent { get; set; }

    public DateTime OccurredAt { get; set; }

    public string? EventType { get; set; }
}
