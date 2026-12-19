namespace ZonarHub.Infrastructure.Persistence.Relational.Rows;

/// <summary>
/// Row of <c>tournament_eligibility_profiles</c>: a tournament eligibility profile of an organization.
/// </summary>
public sealed class EligibilityProfileRow
{
    public Guid Id { get; set; }

    public Guid OrganizationId { get; set; }

    public string Name { get; set; } = string.Empty;

    /// <summary>Lowercase <see cref="Name"/>, set by the API for the case-insensitive unique index.</summary>
    public string NameNormalized { get; set; } = string.Empty;

    public string? Description { get; set; }

    public bool IsActive { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    public DateTime UpdatedAtUtc { get; set; }
}
