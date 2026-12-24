using ZonarHub.Application.Features.TournamentRegistrations;

namespace ZonarHub.Application.Features.PublicRegistrations;

/// <summary>Body of <c>POST /api/public/tournaments/{slug}/registration/code</c> (S2, D4).</summary>
/// <param name="ContactEmail">Address that receives the code (stored lowercase); the same one must submit the registration.</param>
/// <param name="PlayerId">
/// Instead of <paramref name="ContactEmail"/>: a player the visitor chose from the player search, whose stored email
/// receives the code (it is never returned). It takes precedence over <paramref name="ContactEmail"/>; the submission then
/// sends it as <c>contactPlayerId</c>.
/// </param>
public sealed record PublicRegistrationCodeBody(string? ContactEmail, Guid? PlayerId = null);

/// <summary>The code was sent.</summary>
/// <param name="ExpiresInSeconds">Lifetime of the code.</param>
/// <param name="ResendAfterSeconds">Wait before another code may be requested for the same address and tournament.</param>
public sealed record PublicRegistrationCodeResponse(int ExpiresInSeconds, int ResendAfterSeconds);

/// <summary>Body of <c>POST /api/public/tournaments/{slug}/registration</c> (S2, S4, D4).</summary>
/// <param name="ContactEmail">The address the code was sent to.</param>
/// <param name="Code">The 6-digit code of that email.</param>
/// <param name="Participants">One entry per filled slot (1-based) of the tournament's slots.</param>
/// <param name="PublicNameConsent">True when the names may appear in the public confirmed pairs.</param>
/// <param name="ContactPlayerId">
/// Instead of <paramref name="ContactEmail"/>: the chosen participant (<c>playerId</c>) whose stored email received the
/// code; that email becomes the registration's contact email. It takes precedence over <paramref name="ContactEmail"/>.
/// </param>
/// <param name="Availability">Optional availability of the participants, inside the tournament dates.</param>
/// <param name="Team">
/// The team of a teams tournament (required there, refused elsewhere); its members are the participants and
/// <paramref name="Participants"/> is ignored.
/// </param>
public sealed record PublicRegistrationBody(
    string? ContactEmail,
    string? Code,
    IReadOnlyList<PublicParticipantBody>? Participants,
    bool PublicNameConsent = false,
    Guid? ContactPlayerId = null,
    RegistrationAvailabilityBody? Availability = null,
    PublicTeamBody? Team = null);

/// <summary>
/// The team of a public registration of a teams tournament (S2 of teams): an approved team chosen from <c>GET …/teams</c>
/// (<paramref name="TeamId"/>), or a new team (<paramref name="Name"/> and <paramref name="Members"/>) created pending the
/// organizer's approval.
/// </summary>
/// <param name="TeamId">An id returned by the team search; when set, the other fields are ignored.</param>
/// <param name="Name">Name of the new team; unique per organization and sport ignoring case.</param>
/// <param name="Members">
/// The new team's members in order, each a player chosen from the player search (<c>playerId</c>) or typed as a participant
/// (see <see cref="PublicParticipantBody"/>); their <c>slotNumber</c> is ignored.
/// </param>
public sealed record PublicTeamBody(
    Guid? TeamId = null,
    string? Name = null,
    IReadOnlyList<PublicParticipantBody>? Members = null);

/// <summary>
/// A participant of the public form: a player chosen from the player search (<paramref name="PlayerId"/>), or the data typed
/// on the form. A typed player of the organization with the same email (any case) or document is reused as stored, and none
/// of this data is read or written for it (L9); otherwise a new player pending the organizer's approval is created with this
/// data.
/// </summary>
/// <param name="GenderId">Optional id of the <c>genders</c> catalog (<c>GET /api/catalog/genders</c>).</param>
/// <param name="CategoryId">Optional id of the <c>categories</c> catalog (<c>GET /api/catalog/categories</c>).</param>
/// <param name="PlayerId">
/// The id of a player returned by <c>GET …/players</c>; when set, the typed fields are ignored and the stored player
/// (active, approved, of the tournament's organization) registers as stored.
/// </param>
public sealed record PublicParticipantBody(
    int SlotNumber,
    string? FirstName,
    string? LastName,
    string? Email = null,
    string? Phone = null,
    string? DocumentId = null,
    DateOnly? BirthDate = null,
    Guid? GenderId = null,
    Guid? CategoryId = null,
    string? Club = null,
    Guid? PlayerId = null);

/// <summary>The registration was received.</summary>
/// <param name="Reference">Public reference of the registration, to quote to the organizer.</param>
/// <param name="Status"><c>pending</c>, or <c>waitlisted</c> when confirmed plus pending registrations already reach the places.</param>
/// <param name="Payment">Payment state; online payment fields are added here when available, without changing the others.</param>
public sealed record PublicRegistrationSubmittedResponse(
    string Reference,
    string Status,
    PublicRegistrationPaymentResponse Payment);

/// <param name="Status"><c>notRequired</c> (no fee) or <c>pending</c>.</param>
/// <param name="Amount">Fee per pair; null without a fee.</param>
public sealed record PublicRegistrationPaymentResponse(string Status, decimal? Amount);

/// <summary>What the public registration form needs (D4). Dates are calendar days; today is taken in UTC.</summary>
/// <param name="State"><c>open</c>, <c>notStarted</c>, <c>ended</c>, or <c>closed</c> while the organizer keeps the registrations closed.</param>
/// <param name="IsOpen">True when <paramref name="State"/> is <c>open</c>.</param>
/// <param name="OpensOn">First day of the window; null when it does not restrict.</param>
/// <param name="ClosesOn">Last day of the window; null when it does not restrict.</param>
/// <param name="Slots">The slots every registration must fill, in slot order.</param>
/// <param name="CategoryTolerance">The tournament's tolerance: levels a player's category may differ from a slot's category (0 to 3).</param>
/// <param name="ConsentTextKey">Translation key of the consent text for <c>publicNameConsent</c>.</param>
/// <param name="AvailabilityRequested">
/// True when the form asks for the participants' availability; always true for now (reserved to make it per tournament).
/// </param>
/// <param name="TeamMinMembers">Teams tournaments: fewest members of a registered team; null when it does not restrict.</param>
/// <param name="TeamMaxMembers">Teams tournaments: most members of a registered team; null when it does not restrict.</param>
public sealed record PublicRegistrationInfoResponse(
    string Slug,
    string State,
    bool IsOpen,
    DateOnly? OpensOn,
    DateOnly? ClosesOn,
    PublicRegistrationCapacityResponse Capacity,
    PublicRegistrationFeeResponse Fee,
    IReadOnlyList<PublicRegistrationSlotResponse> Slots,
    int CategoryTolerance,
    string ConsentTextKey,
    bool AvailabilityRequested = true,
    int? TeamMinMembers = null,
    int? TeamMaxMembers = null);

/// <param name="MaxPairs">Places of the tournament; null without a limit.</param>
/// <param name="PlacesLeft">Places not taken by confirmed or pending registrations; null without a limit.</param>
/// <param name="WaitlistOnly">True when a new registration goes to the waiting list.</param>
public sealed record PublicRegistrationCapacityResponse(int? MaxPairs, int? PlacesLeft, bool WaitlistOnly);

/// <param name="AmountPerPair">Fee per pair as configured; null without a fee.</param>
/// <param name="Required">True when the fee is positive.</param>
public sealed record PublicRegistrationFeeResponse(decimal? AmountPerPair, bool Required);

/// <summary>Rules of one slot (D3). Null rules do not restrict; the <c>mixed</c> gender admits any gender.</summary>
/// <param name="Required">False when the slot may stay empty.</param>
/// <param name="MinAge">Whole years on today (UTC) from the birth date.</param>
public sealed record PublicRegistrationSlotResponse(
    int SlotNumber,
    string? Label,
    bool Required,
    Guid? GenderId,
    Guid? CategoryId,
    int? MinAge,
    int? MaxAge);

/// <summary>The confirmed registrations of the tournament, in registration order.</summary>
public sealed record PublicConfirmedPairsResponse(IReadOnlyList<PublicConfirmedPairResponse> Items);

/// <summary>
/// A confirmed registration. With name consent it carries the member names; otherwise only <paramref name="LabelKey"/>,
/// the translation key of an anonymous label. A team registration also carries the team name, with or without consent.
/// </summary>
/// <param name="Position">1-based position in the list.</param>
/// <param name="DisplayName">Members joined with " / "; null without consent.</param>
/// <param name="Members">Member names in slot order; empty without consent.</param>
/// <param name="LabelKey">Null with consent.</param>
/// <param name="TeamName">The registered team's name (public, as in the team search); null for a registration of players.</param>
public sealed record PublicConfirmedPairResponse(
    int Position,
    string? DisplayName,
    IReadOnlyList<string> Members,
    string? LabelKey,
    string? TeamName = null);

/// <summary>The players found by <c>GET /api/public/tournaments/{slug}/players</c>, at most <see cref="PublicPlayerSearch.MaxResults"/>.</summary>
public sealed record PublicPlayerSearchResponse(IReadOnlyList<PublicPlayerResponse> Items);

/// <summary>
/// An active, approved player of the tournament's organization, as the public form may show it. Never a full email, nor a
/// phone, document, birth date or organization id.
/// </summary>
/// <param name="Id">Player id, to send back as the participant's <c>playerId</c>.</param>
/// <param name="DisplayName">First and last name separated by a space.</param>
/// <param name="ClubName">The player's club; null when it has none.</param>
/// <param name="CategoryName">Name of the player's category in the <c>categories</c> catalog; null when it has none.</param>
/// <param name="GenderKey">Key of the player's gender in the <c>genders</c> catalog (<c>male</c>, <c>female</c>, <c>unspecified</c>); null when it has none.</param>
/// <param name="AlreadyRegistered">
/// True when the player holds a pending, confirmed or waitlisted registration in this tournament; the form shows it read-only.
/// </param>
/// <param name="MaskedEmail">
/// The stored email as its first character, <c>•••</c> and <c>@domain</c> (<c>a•••@club.test</c>); null without an email.
/// </param>
public sealed record PublicPlayerResponse(
    Guid Id,
    string DisplayName,
    string? ClubName,
    string? CategoryName,
    string? GenderKey,
    bool AlreadyRegistered = false,
    string? MaskedEmail = null);

/// <summary>The teams found by <c>GET /api/public/tournaments/{slug}/teams</c>, at most <see cref="PublicPlayerSearch.MaxResults"/>.</summary>
public sealed record PublicTeamSearchResponse(IReadOnlyList<PublicTeamResponse> Items);

/// <summary>
/// An active, approved team of the tournament's organization and sport, as the public form may show it: never its members,
/// captain, notes or organization id.
/// </summary>
/// <param name="Id">Team id, to send back as the submission's <c>team.teamId</c>.</param>
/// <param name="MemberCount">Number of members.</param>
/// <param name="AlreadyRegistered">True when the team holds a pending, confirmed or waitlisted registration in this tournament.</param>
public sealed record PublicTeamResponse(Guid Id, string Name, int MemberCount, bool AlreadyRegistered);

/// <summary>Stable keys of the public registration texts.</summary>
public static class PublicRegistrationKeys
{
    /// <summary>Consent text shown next to <c>publicNameConsent</c>.</summary>
    public const string ConsentText = "public_registrations.consent.public_name";

    /// <summary>Label of a confirmed registration without name consent.</summary>
    public const string AnonymousPair = "public_registrations.confirmed_pairs.anonymous";

    /// <summary>Email template of the registration code.</summary>
    public const string CodeEmailTemplate = "public_registrations.verification_code";
}
