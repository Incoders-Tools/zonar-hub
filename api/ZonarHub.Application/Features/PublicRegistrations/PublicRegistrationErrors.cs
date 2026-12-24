using ZonarHub.Domain.Common;
using ZonarHub.Domain.Registrations;

namespace ZonarHub.Application.Features.PublicRegistrations;

/// <summary>
/// Errors of the public registration flow. A tournament outside the showcase is
/// <see cref="PublicTournaments.PublicTournamentErrors.NotFound"/>; input errors reuse the <c>players.*</c> and
/// <c>registrations.*</c> codes.
/// </summary>
public static class PublicRegistrationErrors
{
    /// <summary>Today (UTC) is outside the registration window, or the organizer closed the registrations.</summary>
    public static readonly Error Closed = Error.Conflict("public_registrations.closed", "public_registrations.errors.closed");

    /// <summary>Missing, wrong, expired, already used or exhausted code; also a code of another email or tournament.</summary>
    public static readonly Error InvalidCode = Error.Validation("public_registrations.invalid_code", "public_registrations.errors.invalid_code");

    /// <summary>A code for this address and tournament was sent less than the resend wait ago (HTTP 429).</summary>
    public static readonly Error CodeCooldown = Error.Conflict("public_registrations.code_cooldown", "public_registrations.errors.code_cooldown");

    /// <summary>The player search text has fewer than <see cref="PublicPlayerSearch.MinLength"/> characters once trimmed.</summary>
    public static readonly Error SearchTooShort = Error.Validation("public_registrations.search_too_short", "public_registrations.errors.search_too_short");

    /// <summary>
    /// The single public refusal of a participant that matches a stored player of the organization (L9), whatever the cause:
    /// email and document of two players, a deactivated player, one player in two slots, a player already in an active
    /// registration of the tournament, stored data failing the eligibility rules, a rejected player, or a chosen
    /// <c>playerId</c> that is not an active, approved player of the organization. It never tells which one, so the public
    /// form cannot probe stored players.
    /// </summary>
    public static readonly Error ParticipantUnavailable = Error.Conflict("public_registrations.participant_unavailable", "public_registrations.errors.participant_unavailable");

    /// <summary>
    /// The availability of a submission is malformed or breaks its rules (the public form's
    /// <see cref="RegistrationErrors.InvalidAvailability"/>).
    /// </summary>
    public static readonly Error InvalidAvailability = Error.Validation("public_registrations.invalid_availability", "public_registrations.errors.invalid_availability");

    /// <summary>
    /// The chosen contact player (<c>playerId</c> of the code request, <c>contactPlayerId</c> of the submission) cannot
    /// receive the code: not an active, approved player of the tournament's organization, without an email, or (on submit)
    /// not one of the chosen participants. The stored email is never returned.
    /// </summary>
    public static readonly Error ContactPlayerUnavailable = Error.Conflict("public_registrations.contact_player_unavailable", "public_registrations.errors.contact_player_unavailable");
}
