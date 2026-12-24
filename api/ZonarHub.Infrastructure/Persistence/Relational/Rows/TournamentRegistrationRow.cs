namespace ZonarHub.Infrastructure.Persistence.Relational.Rows;

/// <summary>
/// Row of <c>tournament_registrations</c>: a registration to a tournament.
/// </summary>
public sealed class TournamentRegistrationRow
{
    public Guid Id { get; set; }

    public Guid TournamentId { get; set; }

    public Guid OrganizationId { get; set; }

    public string Status { get; set; } = string.Empty;

    public string Source { get; set; } = string.Empty;

    public string PaymentStatus { get; set; } = string.Empty;

    public string? ContactEmail { get; set; }

    public string? Notes { get; set; }

    public bool PublicNameConsent { get; set; }

    /// <summary>Seed rank for the draw (1 is the top seed); only a confirmed registration has one; set by the API.</summary>
    public int? SeedRank { get; set; }

    /// <summary>A participant's gender needs the organizer's review; set on creation, cleared by the API on confirmation.</summary>
    public bool RequiresGenderReview { get; set; }

    /// <summary>When the participants can (or cannot) play, as JSON text; null when not given.</summary>
    public RegistrationAvailabilityDocument? Availability { get; set; }

    /// <summary>The registered team of a teams tournament; null for players, or once the team is deleted.</summary>
    public Guid? TeamId { get; set; }

    /// <summary>False once the status is rejected or cancelled; set by the API.</summary>
    public bool IsActive { get; set; }

    /// <summary>Optimistic concurrency token; the API increments it on every change.</summary>
    public int Revision { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    public DateTime UpdatedAtUtc { get; set; }
}
