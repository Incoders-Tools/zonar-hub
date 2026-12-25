using MediatR;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using ZonarHub.ApiService.Endpoints.Common;
using ZonarHub.Application.Features.TournamentSchedules;
using ZonarHub.Domain.Common;

namespace ZonarHub.ApiService.Endpoints.Admin.Circuit.Tournaments;

/// <summary>
/// Admin court slots and match schedule of a tournament (S2, S3, S5 of <c>match-scheduling.md</c>). Authorization is the
/// draw endpoints': the <c>AdminOrAbove</c> policy, then the tournament tenant rule (unknown tournaments 404
/// <c>tournaments.not_found</c>, tournaments outside the caller's tenant 403 <c>tournaments.forbidden</c>) before
/// anything else.
/// </summary>
public static class AdminTournamentScheduleEndpointsExtensions
{
    private const string Tag = "Admin.TournamentSchedule";
    private const string RoutePrefix = "/api/admin/tournaments/{tournamentId:guid}/schedule";

    private const string ScheduleShape =
        "Returns { items: [{ matchId, courtId, date: YYYY-MM-DD, start: HH:mm, end: HH:mm, locked }] ordered by date, start and match order, unplaced: [{ matchId, reason: no_slot|participant_unavailable|waiting_for_previous_round }] in match order }. Dates and times are the tournament's local wall-clock times. 404 draws.not_found when the tournament has no draw.";

    public static IEndpointRouteBuilder MapAdminTournamentScheduleEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup(RoutePrefix)
            .WithTags(Tag)
            .RequireAuthorization("AdminOrAbove");

        group.MapGet("/slots", GetSlotsAsync)
            .WithName("GetAdminTournamentCourtSlots")
            .WithSummary("List the tournament's court slots")
            .WithDescription("Returns { items: [{ courtId, date: YYYY-MM-DD, start: HH:mm, end: HH:mm }] } ordered by date, start and court name: the days and hours each court can host matches. Slots of courts the tournament no longer uses (GET …/draw/courts) or outside its dates are not listed. The draw does not need to exist.")
            .Produces<TournamentCourtSlotsResponse>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPut("/slots", ReplaceSlotsAsync)
            .WithName("ReplaceAdminTournamentCourtSlots")
            .WithSummary("Replace the tournament's court slots")
            .WithDescription("Body { items: [{ courtId, date: YYYY-MM-DD, start: HH:mm, end: HH:mm }] } replaces the whole set (an empty list clears it) and returns it as GET does. Each court must be one of the tournament's courts (GET …/draw/courts: its selected courts, else the active courts of its complex), each date inside the tournament's start and end dates, each start before its end, at most 500 slots, and no two slots of one court and date may overlap (touching ends are allowed); otherwise, or for a missing items list or a malformed value, 400 schedule.invalid_slots and nothing is written. The draw does not need to exist.")
            .Produces<TournamentCourtSlotsResponse>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapGet("/", GetAsync)
            .WithName("GetAdminTournamentSchedule")
            .WithSummary("Get the match schedule")
            .WithDescription($"{ScheduleShape} unplaced lists the playable matches without an entry that the scheduler cannot place around every stored entry, with the reason; a match unscheduled by hand that still fits is not listed (generating places it). Entries of matches the draw no longer has are ignored.")
            .Produces<TournamentScheduleResponse>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPost("/generate", GenerateAsync)
            .WithName("GenerateAdminTournamentSchedule")
            .WithSummary("Generate the match schedule")
            .WithDescription($"Optional body {{ keepLocked: true (default) | false }}. Places every playable match (byes never) with the deterministic scheduler and replaces the stored entries with the result: with keepLocked the locked entries stay where they are and block their court and participants; without it every match is placed again, unlocked. Rules: matches in round order, each only after the matches feeding it end (knockout winners and losers, a group's matches before its positions, a participant's previous matchday); the earliest free court slot that fits the tournament's matchDurationMinutes (between equal starts, the court first by name); a participant never plays two matches at once; participants imported from registrations (draw participant registrationId) play inside their available windows or outside their unavailable windows; a rest of one match duration between a participant's matches is preferred on the same day but never blocks. {ScheduleShape}")
            .Produces<TournamentScheduleResponse>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPut("/matches/{matchId}", UpdateEntryAsync)
            .WithName("UpdateAdminTournamentScheduleEntry")
            .WithSummary("Place one match by hand")
            .WithDescription("Body { courtId, date: YYYY-MM-DD, start: HH:mm, locked: false (default) }. Stores the match on that court and time (end = start plus the tournament's matchDurationMinutes) and returns { matchId, courtId, date, start, end, locked, warnings }. The move is allowed even when it breaks a rule; warnings lists, in this order, court_busy (another entry on the court overlaps), outside_slot (not inside a slot of that court and date), participant_unavailable (outside a known participant's availability), participant_busy (a known participant plays another overlapping entry) and before_previous_round (a match feeding it ends after it starts). 400 schedule.invalid_entry for a missing or ineligible court (GET …/draw/courts), a date outside the tournament, a malformed date or time, or an end past midnight; 404 schedule.unknown_match for a match the draw does not have or a bye; 404 draws.not_found without a draw.")
            .Produces<TournamentScheduleEntryUpdateResponse>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapDelete("/matches/{matchId}", DeleteEntryAsync)
            .WithName("DeleteAdminTournamentScheduleEntry")
            .WithSummary("Unschedule one match")
            .WithDescription("204. Removes the match's court and time; idempotent for a playable match without one. 404 schedule.unknown_match for a match the draw does not have or a bye; 404 draws.not_found without a draw.")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);

        return app;
    }

    internal static async Task<IResult> GetSlotsAsync(Guid tournamentId, ISender sender, CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetTournamentCourtSlotsQuery(tournamentId), cancellationToken));

    internal static async Task<IResult> ReplaceSlotsAsync(
        Guid tournamentId,
        [FromBody] TournamentCourtSlotsBody body,
        ISender sender,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new ReplaceTournamentCourtSlotsCommand(tournamentId, body), cancellationToken));

    internal static async Task<IResult> GetAsync(Guid tournamentId, ISender sender, CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetTournamentScheduleQuery(tournamentId), cancellationToken));

    internal static async Task<IResult> GenerateAsync(
        Guid tournamentId,
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] GenerateTournamentScheduleBody? body,
        ISender sender,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GenerateTournamentScheduleCommand(tournamentId, body?.KeepLocked ?? true), cancellationToken));

    internal static async Task<IResult> UpdateEntryAsync(
        Guid tournamentId,
        string matchId,
        [FromBody] TournamentScheduleEntryBody body,
        ISender sender,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new UpdateTournamentScheduleEntryCommand(tournamentId, matchId, body), cancellationToken));

    internal static async Task<IResult> DeleteEntryAsync(Guid tournamentId, string matchId, ISender sender, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new DeleteTournamentScheduleEntryCommand(tournamentId, matchId), cancellationToken);
        return AdminTournamentsEndpointsExtensions.IsForbidden(result.Error)
            ? AdminTournamentsEndpointsExtensions.Forbidden(result.Error)
            : result.Match(() => (IResult)TypedResults.NoContent());
    }

    private static IResult Ok<T>(Result<T> result) =>
        AdminTournamentsEndpointsExtensions.IsForbidden(result.Error)
            ? AdminTournamentsEndpointsExtensions.Forbidden(result.Error)
            : result.Match(value => (IResult)TypedResults.Ok(value));
}
