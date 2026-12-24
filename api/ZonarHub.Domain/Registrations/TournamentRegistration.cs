using ZonarHub.Domain.Common;
using ZonarHub.Domain.Organizations;
using ZonarHub.Domain.Teams;
using ZonarHub.Domain.Tournaments;

namespace ZonarHub.Domain.Registrations;

/// <summary>
/// A stored registration of a pair (or of the modality's participants) in a tournament (S4). Writes go through the store
/// functions that apply <see cref="RegistrationRules"/> under a tournament lock and bump <see cref="Revision"/>.
/// </summary>
public sealed class TournamentRegistration : Entity<TournamentRegistrationId>
{
    private TournamentRegistration(TournamentRegistrationId id) : base(id) { }

    public TournamentId TournamentId { get; private set; }
    public OrganizationId OrganizationId { get; private set; }
    public RegistrationStatus Status { get; private set; }
    public RegistrationSource Source { get; private set; }
    public RegistrationPaymentStatus PaymentStatus { get; private set; }
    public string? ContactEmail { get; private set; }
    public string? Notes { get; private set; }
    public bool PublicNameConsent { get; private set; }

    /// <summary>
    /// A participant's gender needs the organizer's review (<see cref="RegistrationRequest.RequiresGenderReview"/>); a
    /// confirmation clears it.
    /// </summary>
    public bool RequiresGenderReview { get; private set; }

    /// <summary>Seed rank for the draw (1 is the top seed); only a confirmed registration has one (<see cref="RegistrationSeeding"/>).</summary>
    public int? SeedRank { get; private set; }

    /// <summary>Participants ordered by slot number.</summary>
    public IReadOnlyList<RegistrationParticipant> Participants { get; private set; } = [];

    /// <summary>When the participants can (or cannot) play; null when not given.</summary>
    public RegistrationAvailability? Availability { get; private set; }

    /// <summary>
    /// The registered team of a teams tournament, whose members (at registration time) are the <see cref="Participants"/>;
    /// null for a registration of players.
    /// </summary>
    public TeamId? TeamId { get; private set; }

    /// <summary>Incremented by every write; the expected value of the next one (optimistic concurrency).</summary>
    public int Revision { get; private set; }

    public DateTime CreatedAtUtc { get; private set; }
    public DateTime UpdatedAtUtc { get; private set; }

    /// <summary>Not rejected nor cancelled: its players cannot join another registration of the tournament.</summary>
    public bool IsActive => RegistrationRules.IsActive(Status);

    public static TournamentRegistration Reconstitute(
        TournamentRegistrationId id,
        TournamentId tournamentId,
        OrganizationId organizationId,
        RegistrationStatus status,
        RegistrationSource source,
        RegistrationPaymentStatus paymentStatus,
        string? contactEmail,
        string? notes,
        bool publicNameConsent,
        IReadOnlyList<RegistrationParticipant> participants,
        int revision,
        DateTime createdAtUtc,
        DateTime updatedAtUtc,
        int? seedRank = null,
        bool requiresGenderReview = false,
        RegistrationAvailability? availability = null,
        TeamId? teamId = null) => new(id)
    {
        TournamentId = tournamentId,
        OrganizationId = organizationId,
        Status = status,
        Source = source,
        PaymentStatus = paymentStatus,
        ContactEmail = contactEmail,
        Notes = notes,
        PublicNameConsent = publicNameConsent,
        RequiresGenderReview = requiresGenderReview,
        SeedRank = seedRank,
        Participants = participants.OrderBy(p => p.SlotNumber).ToList(),
        Availability = availability,
        TeamId = teamId,
        Revision = revision,
        CreatedAtUtc = createdAtUtc,
        UpdatedAtUtc = updatedAtUtc,
    };

    /// <summary>Whether this registration may move to <paramref name="target"/> (<see cref="RegistrationRules.CheckTransition"/>).</summary>
    public Result CheckTransition(RegistrationStatus target, RegistrationCapacity capacity) =>
        RegistrationRules.CheckTransition(Status, target, capacity);
}
