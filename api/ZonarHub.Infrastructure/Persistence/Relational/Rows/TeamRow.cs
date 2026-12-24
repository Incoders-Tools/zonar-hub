namespace ZonarHub.Infrastructure.Persistence.Relational.Rows;

/// <summary>
/// Row of <c>teams</c>: a team of players of an organization, for one sport.
/// </summary>
public sealed class TeamRow
{
    public Guid Id { get; set; }

    public Guid OrganizationId { get; set; }

    public Guid SportId { get; set; }

    public string Name { get; set; } = string.Empty;

    /// <summary>Trimmed lowercase <see cref="Name"/>, set by the API for the case-insensitive unique index per organization and sport.</summary>
    public string NameNormalized { get; set; } = string.Empty;

    public Guid? CategoryId { get; set; }

    public string? LogoUrl { get; set; }

    public string? Notes { get; set; }

    public bool IsActive { get; set; }

    /// <summary>Approval: <c>active</c>, <c>pending_approval</c> or <c>rejected</c> (<c>TeamWireNames</c>).</summary>
    public string Status { get; set; } = "active";

    /// <summary>When the team started waiting for approval; null unless <c>pending_approval</c>.</summary>
    public DateTime? PendingSinceUtc { get; set; }

    /// <summary>One of the team's members, or null.</summary>
    public Guid? CaptainPlayerId { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    public DateTime UpdatedAtUtc { get; set; }
}
