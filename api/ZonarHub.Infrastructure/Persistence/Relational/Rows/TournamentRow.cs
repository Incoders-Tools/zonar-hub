namespace ZonarHub.Infrastructure.Persistence.Relational.Rows;

/// <summary>
/// Row of <c>tournaments</c>: a tournament of an organization.
/// </summary>
public sealed class TournamentRow
{
    public Guid Id { get; set; }

    public Guid OrganizationId { get; set; }

    public Guid? ComplexId { get; set; }

    public Guid SportId { get; set; }

    public string Name { get; set; } = string.Empty;

    public DateOnly StartDate { get; set; }

    public DateOnly EndDate { get; set; }

    public string? Status { get; set; }

    public bool IsActive { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    public DateTime UpdatedAtUtc { get; set; }

    public string? Key { get; set; }

    public Guid? CategoryId { get; set; }

    public Guid? GenderId { get; set; }

    public Guid? ModalityId { get; set; }

    public Guid? TournamentTypeId { get; set; }

    public Guid? RuleSetId { get; set; }

    public DateOnly? RegistrationStartDate { get; set; }

    public DateOnly? RegistrationEndDate { get; set; }

    public int? MaxPairs { get; set; }

    public string? Description { get; set; }

    public string? Rules { get; set; }

    public string? ImageUrl { get; set; }

    public string? CoverImageUrl { get; set; }

    public decimal? RegistrationFeePerPair { get; set; }

    public decimal? PrizeMoney { get; set; }

    public int? PointsToAward { get; set; }

    public decimal? SumValue { get; set; }

    public string? Observations { get; set; }

    public List<Guid> SelectedCourtIds { get; set; } = [];

    public bool IsPublic { get; set; }

    public string? PublicSlug { get; set; }

    public Guid? EligibilityProfileId { get; set; }

    /// <summary>True while the organizer keeps the registrations closed, whatever the registration dates.</summary>
    public bool RegistrationsClosed { get; set; }

    /// <summary>When the registrations were closed; null while they are not.</summary>
    public DateTime? RegistrationsClosedAtUtc { get; set; }

    /// <summary>Levels a player's category may differ from the required one (0 to 3).</summary>
    public int CategoryTolerance { get; set; }

    /// <summary>Teams tournaments: fewest members of a registered team (1 to 50); null does not restrict.</summary>
    public int? TeamMinMembers { get; set; }

    /// <summary>Teams tournaments: most members of a registered team (1 to 50); null does not restrict.</summary>
    public int? TeamMaxMembers { get; set; }

    /// <summary>Fixed duration of every match of the schedule, in minutes (15 to 300).</summary>
    public int MatchDurationMinutes { get; set; }
}
