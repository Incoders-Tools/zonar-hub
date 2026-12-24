using ZonarHub.Domain.Common;
using ZonarHub.Domain.Players;
using ZonarHub.Domain.Teams;
using ZonarHub.Domain.Tournaments;

namespace ZonarHub.Domain.Registrations;

/// <summary>
/// A validated new registration (S4). The store decides the final status from <see cref="RequestedStatus"/> and the
/// tournament's places (<see cref="RegistrationRules.Admit"/>) and checks that every player belongs to the tournament's
/// organization and has no other active registration in it.
/// </summary>
public sealed record RegistrationRequest
{
    public const int MaxNotesLength = 2000;

    private RegistrationRequest() { }

    public TournamentId TournamentId { get; private init; }
    public RegistrationSource Source { get; private init; }
    public RegistrationStatus RequestedStatus { get; private init; }
    public RegistrationPaymentStatus PaymentStatus { get; private init; }
    public string? ContactEmail { get; private init; }
    public string? Notes { get; private init; }
    public bool PublicNameConsent { get; private init; }

    /// <summary>
    /// A participant's gender needs the organizer's review (<see cref="RegistrationEligibility.RequiresGenderReview"/>);
    /// set by <see cref="ForGenderReview"/>.
    /// </summary>
    public bool RequiresGenderReview { get; private init; }

    /// <summary>Participants ordered by slot number.</summary>
    public IReadOnlyList<RegistrationParticipant> Participants { get; private init; } = [];

    /// <summary>When the participants can (or cannot) play; null when not given. Set by <see cref="WithAvailability"/>.</summary>
    public RegistrationAvailability? Availability { get; private init; }

    /// <summary>The registered team of a teams tournament (its members are the participants); null for players.</summary>
    public TeamId? TeamId { get; private init; }

    /// <summary>
    /// The same request held for the organizer: always requested as pending (never confirmed on creation, the store may
    /// still waitlist it), e.g. for a team still pending approval.
    /// </summary>
    public RegistrationRequest HeldPending() => this with { RequestedStatus = RegistrationStatus.Pending };

    /// <summary>The same request with <paramref name="availability"/> (validated against the tournament dates).</summary>
    public RegistrationRequest WithAvailability(RegistrationAvailability? availability) =>
        this with { Availability = availability };

    /// <summary>
    /// The same request held for the organizer's gender review: always requested as pending (never confirmed on
    /// creation, the store may still waitlist it) and flagged.
    /// </summary>
    public RegistrationRequest ForGenderReview() =>
        this with { RequestedStatus = RegistrationStatus.Pending, RequiresGenderReview = true };

    /// <summary>
    /// Validates the input: at least one participant, slot numbers 1..16 (1..<see cref="Team.MaxMembers"/> for a team)
    /// without repeats, distinct non-empty players, a contact email for public submissions, notes up to 2000 characters, and
    /// a pending request (or confirmed from the backoffice).
    /// </summary>
    /// <param name="teamId">The registered team of a teams tournament, whose members are the participants; null for players.</param>
    public static Result<RegistrationRequest> Create(
        TournamentId tournamentId,
        RegistrationSource source,
        RegistrationStatus requestedStatus,
        RegistrationPaymentStatus paymentStatus,
        string? contactEmail,
        string? notes,
        bool publicNameConsent,
        IReadOnlyList<RegistrationParticipant> participants,
        TeamId? teamId = null)
    {
        if (participants is null || participants.Count == 0)
            return Result.Failure<RegistrationRequest>(RegistrationErrors.ParticipantsRequired);

        var maxSlot = teamId is null ? RegistrationParticipant.MaxSlotNumber : Team.MaxMembers;
        if (participants.Any(p => p.SlotNumber < 1 || p.SlotNumber > maxSlot)
            || participants.Select(p => p.SlotNumber).Distinct().Count() != participants.Count)
            return Result.Failure<RegistrationRequest>(RegistrationErrors.InvalidSlot);

        if (participants.Any(p => p.PlayerId.Value == Guid.Empty))
            return Result.Failure<RegistrationRequest>(RegistrationErrors.PlayerRequired);

        if (participants.Select(p => p.PlayerId).Distinct().Count() != participants.Count)
            return Result.Failure<RegistrationRequest>(RegistrationErrors.DuplicatePlayer);

        // Only the backoffice confirms on creation; a public submission always waits for the organizer (S4).
        if (requestedStatus != RegistrationStatus.Pending
            && !(requestedStatus == RegistrationStatus.Confirmed && source == RegistrationSource.Admin))
            return Result.Failure<RegistrationRequest>(RegistrationErrors.InvalidTransition);

        var email = Player.NormalizeEmail(contactEmail);
        if (email is null && source == RegistrationSource.Public)
            return Result.Failure<RegistrationRequest>(RegistrationErrors.ContactEmailRequired);

        if (email is not null && !Player.IsValidEmail(email))
            return Result.Failure<RegistrationRequest>(RegistrationErrors.InvalidContactEmail);

        var trimmedNotes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
        if (trimmedNotes is { Length: > MaxNotesLength })
            return Result.Failure<RegistrationRequest>(RegistrationErrors.NotesTooLong);

        return Result.Success(new RegistrationRequest
        {
            TournamentId = tournamentId,
            Source = source,
            RequestedStatus = requestedStatus,
            PaymentStatus = paymentStatus,
            ContactEmail = email,
            Notes = trimmedNotes,
            PublicNameConsent = publicNameConsent,
            Participants = participants.OrderBy(p => p.SlotNumber).ToList(),
            TeamId = teamId,
        });
    }
}
