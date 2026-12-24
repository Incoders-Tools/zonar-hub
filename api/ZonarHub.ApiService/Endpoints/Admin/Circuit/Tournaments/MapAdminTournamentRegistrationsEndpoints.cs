using MediatR;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using ZonarHub.ApiService.Endpoints.Admin.Circuit.Players;
using ZonarHub.ApiService.Endpoints.Common;
using ZonarHub.Application.Features.TournamentDraws;
using ZonarHub.Application.Features.TournamentRegistrations;
using ZonarHub.Domain.Registrations;

namespace ZonarHub.ApiService.Endpoints.Admin.Circuit.Tournaments;

/// <summary>
/// Admin registrations of a tournament (S4, D2, D3, D5), their manual close and their seed ranks (S1 of
/// <c>public-registrations.md</c>). Every endpoint applies the tournament tenant rule first:
/// unknown tournaments return 404 (<c>tournaments.not_found</c>), tournaments outside the caller's tenant 403
/// (<c>tournaments.forbidden</c>).
/// </summary>
public static class AdminTournamentRegistrationsEndpointsExtensions
{
    private const string Tag = "Admin.TournamentRegistrations";
    private const string RoutePrefix = "/api/admin/tournaments/{tournamentId:guid}/registrations";

    private const string RevisionDescription =
        "Optional body { revision }: when given and no longer current, 409 registrations.concurrent_modification without writing. A change committed by someone else between the read and the write is also 409 registrations.concurrent_modification: nothing was written; read the registration again and retry.";

    public static IEndpointRouteBuilder MapAdminTournamentRegistrationsEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup(RoutePrefix)
            .WithTags(Tag)
            .RequireAuthorization("AdminOrAbove");

        group.MapGet("/", ListAsync)
            .WithName("ListAdminTournamentRegistrations")
            .WithSummary("List the tournament's registrations")
            .WithDescription("Returns { items, capacity: { maxPairs, confirmed, pending, waitlisted, placesLeft } } in creation order. Optional query status pending|confirmed|rejected|waitlisted|cancelled filters the items; capacity always counts every registration. 400 registrations.invalid_status for another status.")
            .Produces<TournamentRegistrationListResponse>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapGet("/{registrationId:guid}", GetAsync)
            .WithName("GetAdminTournamentRegistration")
            .WithSummary("Get a registration")
            .WithDescription("404 registrations.not_found for an unknown id or a registration of another tournament. Send its revision with the status and payment requests.")
            .Produces<TournamentRegistrationResponse>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPost("/", CreateAsync)
            .WithName("CreateAdminTournamentRegistration")
            .WithSummary("Register players in the tournament")
            .WithDescription("Body { participants: [{ slotNumber, playerId }], status pending (default)|confirmed, contactEmail?, notes?, publicNameConsent, availability?, teamId? }. A teams tournament registers a team: teamId is required (400 registrations.team_required) and its members, in the team's order, become the participants (participants is ignored); any other tournament refuses teamId (400 registrations.team_not_allowed). The team must be an active, not rejected team of the tournament's organization and sport (404 registrations.team_not_found) whose member count is within the tournament's teamMinMembers..teamMaxMembers (400 registrations.team_size_out_of_range); 409 registrations.team_already_registered when it already has a pending, confirmed or waitlisted registration in the tournament, 409 registrations.member_already_registered when a member is in another one. A team pending approval keeps its registration pending even when confirmed is requested; confirming the registration approves the team and its members pending approval. Every registration returns team { id, name, memberCount, status } (null for a registration of players). availability is { kind: available|unavailable, windows: [{ date: YYYY-MM-DD, start: HH:mm, end: HH:mm }] }: windows inside the tournament dates, start before end, at most 20, no overlap on one date (400 registrations.invalid_availability); every registration returns it (null when not given). Players must be active players of the tournament's organization (404 registrations.player_not_found). Eligibility (D3) uses the tournament's eligibility profile slots, else its modality (single 1, doubles or none 2, teams up to 50, one per member) with its gender (mixed admits any) and category (one level of tolerance): 400 registrations.invalid_slot, required_slot_missing, gender_mismatch, category_out_of_range, age_out_of_range; other 400 registrations.* for invalid input. A player with the unspecified gender passes a female or male slot, but the registration is then created pending (even when confirmed was requested) with requiresGenderReview true; confirming it clears the flag. A pending registration becomes waitlisted when confirmed plus pending reach maxPairs. paymentStatus starts pending when the tournament has a fee, else notRequired. 409 registrations.player_already_registered, registrations.capacity_reached (confirmed without a place).")
            .Produces<TournamentRegistrationResponse>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        MapTransition(group, "confirm", "Confirm", "Confirm a pending or waitlisted registration", "409 registrations.capacity_reached when confirmed registrations already reach maxPairs. Confirming approves the participants pending approval and, for a team registration, the team and its members pending approval. ");
        MapTransition(group, "reject", "Reject", "Reject a pending registration", string.Empty);
        MapTransition(group, "waitlist", "Waitlist", "Move a pending registration to the waiting list", string.Empty);
        MapTransition(group, "cancel", "Cancel", "Cancel a pending, waitlisted or confirmed registration", string.Empty);

        group.MapPut("/{registrationId:guid}/payment", SetPaymentAsync)
            .WithName("SetAdminTournamentRegistrationPayment")
            .WithSummary("Mark a manual payment")
            .WithDescription($"Body {{ paymentStatus: paid|refunded, revision? }} for cash payments: paid from pending or failed, refunded from paid, in any registration status. 400 registrations.invalid_payment_status for another value; 409 registrations.invalid_payment_transition from another payment status; 404 registrations.not_found. {RevisionDescription}")
            .Produces<TournamentRegistrationResponse>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapPut("/{registrationId:guid}/availability", SetAvailabilityAsync)
            .WithName("SetAdminTournamentRegistrationAvailability")
            .WithSummary("Replace the availability of a registration")
            .WithDescription($"Body {{ availability: {{ kind: available|unavailable, windows: [{{ date: YYYY-MM-DD, start: HH:mm, end: HH:mm }}] }} or null, revision? }}. Returns the registration at its next revision; null clears the availability. Any registration status may change it. Windows must fall inside the tournament's start and end dates, start before they end, be at most 20 and not overlap on one date (touching ends are allowed): else 400 registrations.invalid_availability, also for an unknown kind or a malformed date or time. 404 registrations.not_found. {RevisionDescription}")
            .Produces<TournamentRegistrationResponse>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapGet("/draw-participants", DrawParticipantsAsync)
            .WithName("ListAdminTournamentRegistrationDrawParticipants")
            .WithSummary("Confirmed registrations as draw participants")
            .WithDescription("Returns [{ id, displayName, members, seedRank, separationKey }] in creation order, ready for the draw request participants: id is the registration id, members the player names in slot order, displayName the team's name for a team registration, else the members joined with \" / \", seedRank the registration's seed rank (null when unseeded), separationKey the club all members share, else the first member's club.")
            .Produces<IReadOnlyList<DrawParticipantBody>>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPost("/close", CloseAsync)
            .WithName("CloseAdminTournamentRegistrations")
            .WithSummary("Close the tournament's registrations")
            .WithDescription("204. While closed, the public registration form reports state closed and refuses codes and submissions with 409 public_registrations.closed, whatever the registration dates; the tournament reads registrationsClosed true and registrationsClosedAtUtc the close time. Idempotent: closing a closed tournament keeps the first close time.")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPost("/reopen", ReopenAsync)
            .WithName("ReopenAdminTournamentRegistrations")
            .WithSummary("Reopen the tournament's registrations")
            .WithDescription("204. Clears the manual close (registrationsClosed false, registrationsClosedAtUtc null), so the public form follows the registration dates again. Idempotent.")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPut("/seeds", SetSeedsAsync)
            .WithName("SetAdminTournamentRegistrationSeeds")
            .WithSummary("Set the seed ranks of confirmed registrations")
            .WithDescription("Body { seeds: [{ registrationId, seedRank }] }; 204. seedRank 1 is the top seed and must be at most the number of confirmed registrations; null clears the seed. Registrations not listed keep their seed, and the resulting ranks must stay unique. Every registration whose seed changes moves to its next revision. A registration that stops being confirmed loses its seed. 400 registrations.not_found_in_tournament (not a registration of this tournament), registrations.seed_not_confirmed, registrations.seed_out_of_range, registrations.seed_duplicate (a rank taken by another registration, or a registration listed twice); nothing is written on an error. 409 registrations.concurrent_modification when a registration changed while the seeds were written.")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        return app;
    }

    private static void MapTransition(RouteGroupBuilder group, string action, string name, string summary, string detail)
    {
        Delegate handler = action switch
        {
            "confirm" => ConfirmAsync,
            "reject" => RejectAsync,
            "waitlist" => WaitlistAsync,
            _ => CancelAsync,
        };
        group.MapPost($"/{{registrationId:guid}}/{action}", handler)
            .WithName($"{name}AdminTournamentRegistration")
            .WithSummary(summary)
            .WithDescription($"Returns the registration at its next revision. 409 registrations.invalid_transition outside pending → confirmed|rejected|waitlisted|cancelled, waitlisted → confirmed|cancelled, confirmed → cancelled. {detail}404 registrations.not_found. {RevisionDescription}")
            .Produces<TournamentRegistrationResponse>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);
    }

    internal static async Task<IResult> ListAsync(
        Guid tournamentId,
        [FromQuery] string? status,
        ISender sender,
        CancellationToken cancellationToken) =>
        AdminPlayersEndpointsExtensions.Map(
            await sender.Send(new ListTournamentRegistrationsQuery(tournamentId, status), cancellationToken), list => TypedResults.Ok(list));

    internal static async Task<IResult> GetAsync(Guid tournamentId, Guid registrationId, ISender sender, CancellationToken cancellationToken) =>
        AdminPlayersEndpointsExtensions.Map(
            await sender.Send(new GetTournamentRegistrationQuery(tournamentId, registrationId), cancellationToken), r => TypedResults.Ok(r));

    internal static async Task<IResult> CreateAsync(
        Guid tournamentId,
        [FromBody] CreateRegistrationBody body,
        ISender sender,
        CancellationToken cancellationToken) =>
        AdminPlayersEndpointsExtensions.Map(
            await sender.Send(new CreateTournamentRegistrationCommand(tournamentId, body), cancellationToken),
            r => TypedResults.Created($"/api/admin/tournaments/{tournamentId}/registrations/{r.Id}", r));

    internal static Task<IResult> ConfirmAsync(
        Guid tournamentId,
        Guid registrationId,
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] RegistrationRevisionBody? body,
        ISender sender,
        CancellationToken cancellationToken) =>
        TransitionAsync(tournamentId, registrationId, RegistrationStatus.Confirmed, body, sender, cancellationToken);

    internal static Task<IResult> RejectAsync(
        Guid tournamentId,
        Guid registrationId,
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] RegistrationRevisionBody? body,
        ISender sender,
        CancellationToken cancellationToken) =>
        TransitionAsync(tournamentId, registrationId, RegistrationStatus.Rejected, body, sender, cancellationToken);

    internal static Task<IResult> WaitlistAsync(
        Guid tournamentId,
        Guid registrationId,
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] RegistrationRevisionBody? body,
        ISender sender,
        CancellationToken cancellationToken) =>
        TransitionAsync(tournamentId, registrationId, RegistrationStatus.Waitlisted, body, sender, cancellationToken);

    internal static Task<IResult> CancelAsync(
        Guid tournamentId,
        Guid registrationId,
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] RegistrationRevisionBody? body,
        ISender sender,
        CancellationToken cancellationToken) =>
        TransitionAsync(tournamentId, registrationId, RegistrationStatus.Cancelled, body, sender, cancellationToken);

    internal static async Task<IResult> SetPaymentAsync(
        Guid tournamentId,
        Guid registrationId,
        [FromBody] RegistrationPaymentBody body,
        ISender sender,
        CancellationToken cancellationToken) =>
        AdminPlayersEndpointsExtensions.Map(
            await sender.Send(
                new SetTournamentRegistrationPaymentCommand(tournamentId, registrationId, body.PaymentStatus, body.Revision), cancellationToken),
            r => TypedResults.Ok(r));

    internal static async Task<IResult> SetAvailabilityAsync(
        Guid tournamentId,
        Guid registrationId,
        [FromBody] RegistrationAvailabilityUpdateBody body,
        ISender sender,
        CancellationToken cancellationToken) =>
        AdminPlayersEndpointsExtensions.Map(
            await sender.Send(
                new SetTournamentRegistrationAvailabilityCommand(tournamentId, registrationId, body.Availability, body.Revision), cancellationToken),
            r => TypedResults.Ok(r));

    internal static async Task<IResult> DrawParticipantsAsync(Guid tournamentId, ISender sender, CancellationToken cancellationToken) =>
        AdminPlayersEndpointsExtensions.Map(
            await sender.Send(new ListRegistrationDrawParticipantsQuery(tournamentId), cancellationToken), list => TypedResults.Ok(list));

    internal static Task<IResult> CloseAsync(Guid tournamentId, ISender sender, CancellationToken cancellationToken) =>
        SetClosedAsync(tournamentId, true, sender, cancellationToken);

    internal static Task<IResult> ReopenAsync(Guid tournamentId, ISender sender, CancellationToken cancellationToken) =>
        SetClosedAsync(tournamentId, false, sender, cancellationToken);

    internal static async Task<IResult> SetSeedsAsync(
        Guid tournamentId,
        [FromBody] RegistrationSeedsBody body,
        ISender sender,
        CancellationToken cancellationToken) =>
        NoContent(await sender.Send(new SetTournamentRegistrationSeedsCommand(tournamentId, body.Seeds), cancellationToken));

    private static async Task<IResult> SetClosedAsync(Guid tournamentId, bool closed, ISender sender, CancellationToken cancellationToken) =>
        NoContent(await sender.Send(new SetTournamentRegistrationsClosedCommand(tournamentId, closed), cancellationToken));

    private static IResult NoContent(ZonarHub.Domain.Common.Result result) =>
        AdminTournamentsEndpointsExtensions.IsForbidden(result.Error)
            ? AdminTournamentsEndpointsExtensions.Forbidden(result.Error)
            : result.Match(() => TypedResults.NoContent());

    private static async Task<IResult> TransitionAsync(
        Guid tournamentId,
        Guid registrationId,
        RegistrationStatus target,
        RegistrationRevisionBody? body,
        ISender sender,
        CancellationToken cancellationToken) =>
        AdminPlayersEndpointsExtensions.Map(
            await sender.Send(
                new TransitionTournamentRegistrationCommand(tournamentId, registrationId, target, body?.Revision), cancellationToken),
            r => TypedResults.Ok(r));
}
