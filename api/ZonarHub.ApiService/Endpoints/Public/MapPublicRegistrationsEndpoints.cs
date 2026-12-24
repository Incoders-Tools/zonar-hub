using MediatR;
using Microsoft.AspNetCore.Mvc;
using ZonarHub.ApiService.Endpoints.Common;
using ZonarHub.ApiService.Security;
using ZonarHub.Application.Features.PublicRegistrations;
using ZonarHub.Domain.Common;

namespace ZonarHub.ApiService.Endpoints.Public;

/// <summary>
/// Anonymous registration of a public tournament by its share slug (S2, S4, D4). The group is explicitly opened
/// (<c>AllowAnonymous</c>). Tournaments the public page does not show (not public, inactive, cancelled, unknown or
/// malformed slug) are 404 <c>public_tournaments.not_found</c> on every route. No response carries organization ids,
/// full emails, phones, documents or birth dates; only the player search returns player ids, of active approved players, to
/// send back as a participant's <c>playerId</c> (or as the contact player), with a masked email. The team search returns
/// only team ids, names, member counts and whether a team is registered, never its members.
/// </summary>
public static class PublicRegistrationsEndpointsExtensions
{
    private const string Tag = "Public.Registrations";
    private const string RoutePrefix = "/api/public/tournaments/{slug}";

    /// <summary>Places change with every registration, so the form data is cached briefly.</summary>
    private const string InfoCacheControl = "public, max-age=15";

    private const string ConfirmedPairsCacheControl = "public, max-age=60";

    /// <summary>Player and team names change and must not linger in shared caches.</summary>
    private const string PlayerSearchCacheControl = "no-store";

    public static IEndpointRouteBuilder MapPublicRegistrationsEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup(RoutePrefix)
            .WithTags(Tag)
            .AllowAnonymous();

        group.MapGet("/registration", GetInfoAsync)
            .WithName("GetPublicTournamentRegistration")
            .WithSummary("Get the registration form data of a public tournament")
            .WithDescription("Anonymous. Returns { slug, state open|notStarted|ended|closed, isOpen, opensOn, closesOn, capacity: { maxPairs, placesLeft, waitlistOnly }, fee: { amountPerPair, required }, slots: [{ slotNumber, label, required, genderId, categoryId, minAge, maxAge }], categoryTolerance, consentTextKey, availabilityRequested, teamMinMembers, teamMaxMembers }. teamMinMembers and teamMaxMembers are the team size of a teams tournament (null when a bound does not restrict, and always null for other modalities); a teams tournament has one optional slot per member, up to 50. availabilityRequested is always true for now: the form asks for the participants' availability (reserved to become per tournament). categoryTolerance is the tournament's setting (0 to 3, 0 by default): the levels a player's category may differ from a slot's categoryId. The window is registrationStartDate..registrationEndDate inclusive, today in UTC; a missing date does not restrict. state is closed (isOpen false) while the organizer keeps the registrations closed, whatever the dates. placesLeft counts confirmed and pending registrations; waitlistOnly means a new registration is waitlisted. Slots come from the tournament's active eligibility profile, else from its modality, gender and category (an inactive profile is ignored); genderId and categoryId are ids of the anonymous catalogs /api/catalog/genders and /api/catalog/categories, null means no rule, the mixed gender admits any, and the unspecified gender passes a female or male slot pending the organizer's review. 404 eligibility_profiles.not_found when the referenced profile is not the organization's. Cacheable for 15 seconds.")
            .Produces<PublicRegistrationInfoResponse>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPost("/registration/code", SendCodeAsync)
            .WithName("SendPublicTournamentRegistrationCode")
            .WithSummary("Email a registration code")
            .WithDescription("Anonymous. Body { contactEmail } or { playerId }. With playerId (a player chosen from GET …/players) the code goes to that player's stored email, which is never returned; playerId takes precedence over contactEmail, and the player must be an active, approved player of the tournament's organization with an email, else 409 public_registrations.contact_player_unavailable. Sends a 6-digit code valid for 15 minutes, only for this tournament and address (not the sign-up code); a new code replaces the previous one. Returns 202 { expiresInSeconds, resendAfterSeconds }. 400 registrations.contact_email_required or registrations.invalid_contact_email; 409 public_registrations.closed outside the registration window or while the organizer keeps the registrations closed; 429 public_registrations.code_cooldown when a code was sent to the same address for this tournament less than 60 seconds ago. Rate limited per caller (policy public-registration-code, Security:PublicRegistrationCodePermitLimit per Security:WindowSeconds): 429 without body when exceeded.")
            .Produces<PublicRegistrationCodeResponse>(StatusCodes.Status202Accepted)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .RequireRateLimiting(ApiRateLimitPolicies.PublicRegistrationCode);

        group.MapPost("/registration", SubmitAsync)
            .WithName("SubmitPublicTournamentRegistration")
            .WithSummary("Register a pair (or a team) with the emailed code")
            .WithDescription("Anonymous. Body { contactEmail or contactPlayerId, code, participants: [{ slotNumber, playerId? } or { slotNumber, firstName, lastName, email?, phone?, documentId?, birthDate?, genderId?, categoryId?, club? }], publicNameConsent, availability?, team? }. Teams tournaments register a team instead of participants (participants is then ignored): team { teamId } is an active, approved team chosen from GET …/teams, whose members in order are registered as stored (a member may still be pending approval); team { name, members: [{ playerId } or typed participant] } creates a new team with status pending_approval, its typed members becoming players pending approval as below (slotNumber is ignored; the order is kept). 400 registrations.team_required without team in a teams tournament and registrations.team_not_allowed with one in any other; 404 registrations.team_not_found for a teamId that is not an active, approved team of the organization and the tournament's sport; 400 registrations.team_size_out_of_range outside teamMinMembers..teamMaxMembers; 400 teams.name_required, teams.name_too_long or teams.too_many_members (over 50) and 409 teams.name_taken for a new team; 409 registrations.team_already_registered when the chosen team already has a pending, confirmed or waitlisted registration in the tournament; 409 registrations.member_already_registered when a member of the chosen team, or one chosen by playerId, is already in another active registration of the tournament (a typed member keeps the single participant_unavailable). For a team, contactPlayerId may be any member (of the chosen team, or chosen by playerId) whose stored email received the code. contactPlayerId (instead of contactEmail, and taking precedence) must be the playerId of one of the participants and the player whose stored email received the code; that email becomes the registration's contact email (409 public_registrations.contact_player_unavailable when it is not a chosen participant or not an active, approved player of the organization with an email). availability is { kind: available|unavailable, windows: [{ date: YYYY-MM-DD, start: HH:mm, end: HH:mm }] }: windows inside the tournament dates, start before end, at most 20, no overlap on one date, else 400 public_registrations.invalid_availability (checked with the other input, before the code). A participant with playerId is the player chosen from GET …/players (its typed fields are ignored); it must be an active, approved player of the tournament's organization. Any other participant is the organization's player with that email (any case), else with that document, else a new player created with status pending_approval from the typed data; an existing player is reused as stored and never written from the public form, and its stored data is what the eligibility rules read (with the tournament's categoryTolerance). Returns 201 { reference, status pending|waitlisted, payment: { status notRequired|pending, amount } } (waitlisted when confirmed plus pending registrations reach maxPairs); the organizer confirms or rejects it. A participant with the unspecified gender in a female or male slot is accepted and flags the registration for the organizer's gender review. Nothing is written on an error and the code stays usable: 400 public_registrations.invalid_code (missing, wrong, expired, used, of another address or tournament; 5 wrong attempts remove the code), 400 players.* (including players.gender_not_allowed for a gender without appliesToPlayers) and registrations.* for invalid typed participants, duplicate_player (also the same playerId twice), slot errors and eligibility errors of new participants (gender_mismatch, category_out_of_range, age_out_of_range; missing data fails the rule that needs it), 404 eligibility_profiles.not_found, 409 public_registrations.closed (outside the window or closed by the organizer), 409 public_registrations.participant_unavailable whenever a participant matches a stored player who cannot join, including a playerId that is unknown, of another organization, inactive, pending approval or rejected, and a typed match of a rejected player (any cause, never detailed). Rate limited per caller (policy anonymous-auth).")
            .Produces<PublicRegistrationSubmittedResponse>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .RequireRateLimiting(ApiRateLimitPolicies.AnonymousAuth);

        group.MapGet("/players", SearchPlayersAsync)
            .WithName("SearchPublicTournamentPlayers")
            .WithSummary("Search the players a public registration may pick")
            .WithDescription("Anonymous. Query q: at least 3 characters once trimmed (400 public_registrations.search_too_short), matched case- and accent-insensitively against first name, last name and display name. Returns 200 { items: [{ id, displayName, clubName, categoryName, genderKey, alreadyRegistered, maskedEmail }] } with at most 8 active, approved players of the tournament's organization, ordered by last name and first name; clubName and categoryName may be null, genderKey is the genders catalog key or null. alreadyRegistered is true when the player holds a pending, confirmed or waitlisted registration in this tournament (show it read-only). maskedEmail is the first character, ••• and @domain of the stored email (a•••@club.test), null without one; send the id as the code request's playerId to use that email. Players pending approval, rejected or inactive players and players of other organizations are never returned, nor any full email, phone, document or birth date. Send id back as the participant's playerId on submit. Rate limited per caller (policy public-player-search, Security:PublicPlayerSearchPermitLimit per Security:WindowSeconds): 429 without body when exceeded. Not cached (Cache-Control: no-store).")
            .Produces<PublicPlayerSearchResponse>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .RequireRateLimiting(ApiRateLimitPolicies.PublicPlayerSearch);

        group.MapGet("/teams", SearchTeamsAsync)
            .WithName("SearchPublicTournamentTeams")
            .WithSummary("Search the teams a public registration may pick")
            .WithDescription("Anonymous. Query q: at least 3 characters once trimmed (400 public_registrations.search_too_short), matched case- and accent-insensitively against the team name. Returns 200 { items: [{ id, name, memberCount, alreadyRegistered }] } with at most 8 active, approved teams of the tournament's organization and sport, ordered by name. alreadyRegistered is true when the team holds a pending, confirmed or waitlisted registration in this tournament. Teams pending approval, rejected or inactive teams, teams of other sports or organizations, and any member, captain or note are never returned. Send id back as the submission's team.teamId. Rate limited per caller like the player search (policy public-player-search): 429 without body when exceeded. Not cached (Cache-Control: no-store).")
            .Produces<PublicTeamSearchResponse>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .RequireRateLimiting(ApiRateLimitPolicies.PublicPlayerSearch);

        group.MapGet("/confirmed-pairs", GetConfirmedPairsAsync)
            .WithName("GetPublicTournamentConfirmedPairs")
            .WithSummary("List the confirmed pairs of a public tournament")
            .WithDescription("Anonymous. Returns { items: [{ position, displayName, members, labelKey }] } in registration order. Registrations whose participants consented carry displayName (members joined with \" / \") and members (names in slot order); the others carry only labelKey public_registrations.confirmed_pairs.anonymous. Cacheable for 60 seconds.")
            .Produces<PublicConfirmedPairsResponse>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status404NotFound);

        return app;
    }

    internal static async Task<IResult> GetInfoAsync(string slug, HttpContext httpContext, ISender sender, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetPublicRegistrationInfoQuery(slug), cancellationToken);
        return result.Match(info => Cached(httpContext, TypedResults.Ok(info), InfoCacheControl));
    }

    internal static async Task<IResult> SendCodeAsync(
        string slug,
        [FromBody] PublicRegistrationCodeBody body,
        ISender sender,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SendPublicRegistrationCodeCommand(slug, body), cancellationToken);
        if (result.IsFailure && result.Error == PublicRegistrationErrors.CodeCooldown)
            return TooManyRequests(result.Error);

        return result.Match(sent => TypedResults.Accepted((string?)null, sent));
    }

    internal static async Task<IResult> SubmitAsync(
        string slug,
        [FromBody] PublicRegistrationBody body,
        ISender sender,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SubmitPublicRegistrationCommand(slug, body), cancellationToken);
        return result.Match(submitted => TypedResults.Created((string?)null, submitted));
    }

    internal static async Task<IResult> SearchPlayersAsync(
        string slug,
        [FromQuery] string? q,
        HttpContext httpContext,
        ISender sender,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SearchPublicPlayersQuery(slug, q), cancellationToken);
        return result.Match(players => Cached(httpContext, TypedResults.Ok(players), PlayerSearchCacheControl));
    }

    internal static async Task<IResult> SearchTeamsAsync(
        string slug,
        [FromQuery] string? q,
        HttpContext httpContext,
        ISender sender,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SearchPublicTeamsQuery(slug, q), cancellationToken);
        return result.Match(teams => Cached(httpContext, TypedResults.Ok(teams), PlayerSearchCacheControl));
    }

    internal static async Task<IResult> GetConfirmedPairsAsync(string slug, HttpContext httpContext, ISender sender, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetPublicConfirmedPairsQuery(slug), cancellationToken);
        return result.Match(pairs => Cached(httpContext, TypedResults.Ok(pairs), ConfirmedPairsCacheControl));
    }

    /// <summary>The resend wait is a throttle, so it is answered as 429 with the same problem shape as other errors.</summary>
    private static IResult TooManyRequests(Error error) => TypedResults.Problem(
        title: "Too many requests",
        detail: error.MessageKey,
        statusCode: StatusCodes.Status429TooManyRequests,
        extensions: new Dictionary<string, object?> { ["code"] = error.Code });

    private static IResult Cached(HttpContext httpContext, IResult result, string cacheControl)
    {
        httpContext.Response.Headers.CacheControl = cacheControl;
        return result;
    }
}
