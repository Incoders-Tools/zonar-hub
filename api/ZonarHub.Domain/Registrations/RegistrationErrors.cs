using ZonarHub.Domain.Common;

namespace ZonarHub.Domain.Registrations;

/// <summary>
/// Registration errors. Codes are stable: the store refusals (<see cref="FromStoreCode"/>) are the exact messages the
/// SQL functions of migration <c>20261110100000_tournament_registrations</c> raise with SQLSTATE <c>PT409</c>.
/// </summary>
public static class RegistrationErrors
{
    public static readonly Error NotFound = Error.NotFound("registrations.not_found", "registrations.errors.not_found");
    public static readonly Error CapacityReached = Error.Conflict("registrations.capacity_reached", "registrations.errors.capacity_reached");
    public static readonly Error PlayerAlreadyRegistered = Error.Conflict("registrations.player_already_registered", "registrations.errors.player_already_registered");
    public static readonly Error ConcurrentModification = Error.Conflict("registrations.concurrent_modification", "registrations.errors.concurrent_modification");
    public static readonly Error InvalidTransition = Error.Conflict("registrations.invalid_transition", "registrations.errors.invalid_transition");
    public static readonly Error TournamentNotFound = Error.NotFound("registrations.tournament_not_found", "registrations.errors.tournament_not_found");
    public static readonly Error PlayerNotFound = Error.NotFound("registrations.player_not_found", "registrations.errors.player_not_found");
    public static readonly Error ParticipantsRequired = Error.Validation("registrations.participants_required", "registrations.errors.participants_required");
    public static readonly Error InvalidSlot = Error.Validation("registrations.invalid_slot", "registrations.errors.invalid_slot");
    public static readonly Error DuplicatePlayer = Error.Validation("registrations.duplicate_player", "registrations.errors.duplicate_player");
    public static readonly Error PlayerRequired = Error.Validation("registrations.player_required", "registrations.errors.player_required");
    public static readonly Error ContactEmailRequired = Error.Validation("registrations.contact_email_required", "registrations.errors.contact_email_required");
    public static readonly Error InvalidContactEmail = Error.Validation("registrations.invalid_contact_email", "registrations.errors.invalid_contact_email");
    public static readonly Error NotesTooLong = Error.Validation("registrations.notes_too_long", "registrations.errors.notes_too_long");

    /// <summary>
    /// Malformed availability, or windows outside the tournament dates, not starting before they end, more than
    /// <see cref="RegistrationAvailability.MaxWindows"/>, or overlapping on one date.
    /// </summary>
    public static readonly Error InvalidAvailability = Error.Validation("registrations.invalid_availability", "registrations.errors.invalid_availability");

    // D3 eligibility (RegistrationEligibility).
    public static readonly Error RequiredSlotMissing = Error.Validation("registrations.required_slot_missing", "registrations.errors.required_slot_missing");
    public static readonly Error GenderMismatch = Error.Validation("registrations.gender_mismatch", "registrations.errors.gender_mismatch");
    public static readonly Error CategoryOutOfRange = Error.Validation("registrations.category_out_of_range", "registrations.errors.category_out_of_range");
    public static readonly Error AgeOutOfRange = Error.Validation("registrations.age_out_of_range", "registrations.errors.age_out_of_range");

    /// <summary>A status the request may not ask for (unknown, or not pending/confirmed on creation).</summary>
    public static readonly Error InvalidStatus = Error.Validation("registrations.invalid_status", "registrations.errors.invalid_status");

    /// <summary>A payment status the backoffice may not mark (only paid and refunded).</summary>
    public static readonly Error InvalidPaymentStatus = Error.Validation("registrations.invalid_payment_status", "registrations.errors.invalid_payment_status");

    /// <summary>The current payment status does not allow the mark (paid needs pending or failed, refunded needs paid).</summary>
    public static readonly Error InvalidPaymentTransition = Error.Conflict("registrations.invalid_payment_transition", "registrations.errors.invalid_payment_transition");

    // Seeds (RegistrationSeeding).
    /// <summary>A seed entry names a registration that is not one of the tournament's.</summary>
    public static readonly Error NotFoundInTournament = Error.Validation("registrations.not_found_in_tournament", "registrations.errors.not_found_in_tournament");

    /// <summary>A seed entry names a registration that is not confirmed.</summary>
    public static readonly Error SeedNotConfirmed = Error.Validation("registrations.seed_not_confirmed", "registrations.errors.seed_not_confirmed");

    /// <summary>A seed rank below 1 or above the number of confirmed registrations.</summary>
    public static readonly Error SeedOutOfRange = Error.Validation("registrations.seed_out_of_range", "registrations.errors.seed_out_of_range");

    /// <summary>Two registrations would share a seed rank, or one registration is listed twice.</summary>
    public static readonly Error SeedDuplicate = Error.Validation("registrations.seed_duplicate", "registrations.errors.seed_duplicate");

    // Teams (S1, S3, S4 of teams).
    /// <summary>A teams tournament registers a team: the request has no <c>teamId</c>.</summary>
    public static readonly Error TeamRequired = Error.Validation("registrations.team_required", "registrations.errors.team_required");

    /// <summary>A tournament of another modality registers players: the request has a team.</summary>
    public static readonly Error TeamNotAllowed = Error.Validation("registrations.team_not_allowed", "registrations.errors.team_not_allowed");

    /// <summary>The team is not an active team of the tournament's organization and sport that may register (not rejected).</summary>
    public static readonly Error TeamNotFound = Error.NotFound("registrations.team_not_found", "registrations.errors.team_not_found");

    /// <summary>The team's member count is outside the tournament's <c>teamMinMembers</c>..<c>teamMaxMembers</c>.</summary>
    public static readonly Error TeamSizeOutOfRange = Error.Validation("registrations.team_size_out_of_range", "registrations.errors.team_size_out_of_range");

    /// <summary>A member of the team is already in another pending, confirmed or waitlisted registration of the tournament (S3).</summary>
    public static readonly Error MemberAlreadyRegistered = Error.Conflict("registrations.member_already_registered", "registrations.errors.member_already_registered");

    /// <summary>The team already has a pending, confirmed or waitlisted registration in the tournament.</summary>
    public static readonly Error TeamAlreadyRegistered = Error.Conflict("registrations.team_already_registered", "registrations.errors.team_already_registered");

    private static readonly IReadOnlyDictionary<string, Error> StoreRefusals = new[]
    {
        CapacityReached, PlayerAlreadyRegistered, ConcurrentModification, InvalidTransition, TournamentNotFound, PlayerNotFound,
        TeamAlreadyRegistered,
    }.ToDictionary(error => error.Code, StringComparer.Ordinal);

    /// <summary>The error of a store refusal message; null for any other text.</summary>
    public static Error? FromStoreCode(string? code) =>
        code is not null && StoreRefusals.TryGetValue(code, out var error) ? error : null;
}
