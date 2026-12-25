using MediatR;
using ZonarHub.Application.Abstractions;
using ZonarHub.Domain.Common;
using ZonarHub.Domain.Organizations;
using ZonarHub.Domain.Scheduling;
using ZonarHub.Domain.Users;

namespace ZonarHub.Application.Features.TournamentSchedules;

/// <summary>The tournament's court slots (S2).</summary>
public sealed record GetTournamentCourtSlotsQuery(Guid TournamentId) : IRequest<Result<TournamentCourtSlotsResponse>>;

/// <summary>Replaces the tournament's court slots with <paramref name="Body"/> (S2).</summary>
public sealed record ReplaceTournamentCourtSlotsCommand(Guid TournamentId, TournamentCourtSlotsBody Body)
    : IRequest<Result<TournamentCourtSlotsResponse>>;

/// <summary>The tournament's schedule with the matches the engine cannot place (S5).</summary>
public sealed record GetTournamentScheduleQuery(Guid TournamentId) : IRequest<Result<TournamentScheduleResponse>>;

/// <summary>Places the draw's matches on the court slots and stores the result (S3).</summary>
public sealed record GenerateTournamentScheduleCommand(Guid TournamentId, bool KeepLocked)
    : IRequest<Result<TournamentScheduleResponse>>;

/// <summary>Places one match by hand (S5: "el admin puede mover partidos a mano").</summary>
public sealed record UpdateTournamentScheduleEntryCommand(Guid TournamentId, string MatchId, TournamentScheduleEntryBody Body)
    : IRequest<Result<TournamentScheduleEntryUpdateResponse>>;

/// <summary>Removes the court and time of one match.</summary>
public sealed record DeleteTournamentScheduleEntryCommand(Guid TournamentId, string MatchId) : IRequest<Result>;

/// <summary>Base of the schedule handlers: every one applies the draw endpoints' tenant rule first.</summary>
public abstract class TournamentScheduleHandlerBase
{
    private protected TournamentScheduleHandlerBase(
        ICurrentUser currentUser,
        IUserRepository users,
        IOrganizationRepository organizations,
        ITournamentAdminRepository tournaments,
        ITournamentDrawRepository draws,
        ITournamentScheduleRepository schedules,
        ITournamentRegistrationRepository registrations,
        ICourtRepository courts,
        IComplexRepository complexes) =>
        Scope = new TournamentScheduleScope(
            currentUser, users, organizations, tournaments, draws, schedules, registrations, courts, complexes);

    private protected TournamentScheduleScope Scope { get; }
}

/// <remarks>Stored slots of courts the tournament can no longer use, or outside its dates, are not listed.</remarks>
public sealed class GetTournamentCourtSlotsHandler(
    ICurrentUser currentUser,
    IUserRepository users,
    IOrganizationRepository organizations,
    ITournamentAdminRepository tournaments,
    ITournamentDrawRepository draws,
    ITournamentScheduleRepository schedules,
    ITournamentRegistrationRepository registrations,
    ICourtRepository courts,
    IComplexRepository complexes)
    : TournamentScheduleHandlerBase(currentUser, users, organizations, tournaments, draws, schedules, registrations, courts, complexes),
        IRequestHandler<GetTournamentCourtSlotsQuery, Result<TournamentCourtSlotsResponse>>
{
    public async Task<Result<TournamentCourtSlotsResponse>> Handle(GetTournamentCourtSlotsQuery request, CancellationToken cancellationToken)
    {
        var tournament = await Scope.LoadTournamentAsync(request.TournamentId, cancellationToken);
        if (tournament.IsFailure)
            return Result.Failure<TournamentCourtSlotsResponse>(tournament.Error);

        var eligible = await Scope.EligibleCourtsAsync(tournament.Value, cancellationToken);
        var slots = await Scope.SlotsAsync(tournament.Value, eligible, cancellationToken);
        return Result.Success(new TournamentCourtSlotsResponse(slots.Select(TournamentScheduleWire.ToResponse).ToList()));
    }
}

/// <remarks>
/// The whole set is validated by <see cref="CourtSlots.Validate"/> against the tournament's eligible courts and dates
/// (exact <c>YYYY-MM-DD</c> and <c>HH:mm</c> values); any failure is <see cref="ScheduleErrors.InvalidSlots"/> and writes
/// nothing. The draw does not need to exist.
/// </remarks>
public sealed class ReplaceTournamentCourtSlotsHandler(
    ICurrentUser currentUser,
    IUserRepository users,
    IOrganizationRepository organizations,
    ITournamentAdminRepository tournaments,
    ITournamentDrawRepository draws,
    ITournamentScheduleRepository schedules,
    ITournamentRegistrationRepository registrations,
    ICourtRepository courts,
    IComplexRepository complexes)
    : TournamentScheduleHandlerBase(currentUser, users, organizations, tournaments, draws, schedules, registrations, courts, complexes),
        IRequestHandler<ReplaceTournamentCourtSlotsCommand, Result<TournamentCourtSlotsResponse>>
{
    public async Task<Result<TournamentCourtSlotsResponse>> Handle(ReplaceTournamentCourtSlotsCommand request, CancellationToken cancellationToken)
    {
        var tournament = await Scope.LoadTournamentAsync(request.TournamentId, cancellationToken);
        if (tournament.IsFailure)
            return Result.Failure<TournamentCourtSlotsResponse>(tournament.Error);

        if (request.Body?.Items is not { } items)
            return Result.Failure<TournamentCourtSlotsResponse>(ScheduleErrors.InvalidSlots);

        var parsed = new List<CourtSlot?>(items.Count);
        foreach (var item in items)
        {
            if (item?.CourtId is not { } courtId
                || !TournamentScheduleWire.TryParseDate(item.Date, out var date)
                || !TournamentScheduleWire.TryParseTime(item.Start, out var start)
                || !TournamentScheduleWire.TryParseTime(item.End, out var end))
                return Result.Failure<TournamentCourtSlotsResponse>(ScheduleErrors.InvalidSlots);

            parsed.Add(new CourtSlot(courtId, date, start, end));
        }

        var eligible = await Scope.EligibleCourtsAsync(tournament.Value, cancellationToken);
        var valid = CourtSlots.Validate(
            parsed, eligible.Select(court => court.Id.Value).ToHashSet(), tournament.Value.StartDate, tournament.Value.EndDate);
        if (valid.IsFailure)
            return Result.Failure<TournamentCourtSlotsResponse>(valid.Error);

        await Scope.Schedules.ReplaceSlotsAsync(tournament.Value.Id, valid.Value, cancellationToken);
        var slots = await Scope.SlotsAsync(tournament.Value, eligible, cancellationToken);
        return Result.Success(new TournamentCourtSlotsResponse(slots.Select(TournamentScheduleWire.ToResponse).ToList()));
    }
}

/// <remarks>
/// <see cref="ZonarHub.Application.Features.TournamentDraws.TournamentDrawErrors.NotFound"/> when the tournament has no
/// draw. The unplaced matches are those without an entry that the engine cannot place around every stored entry, with
/// its reason; a match unscheduled by hand that still fits is not listed (generating places it).
/// </remarks>
public sealed class GetTournamentScheduleHandler(
    ICurrentUser currentUser,
    IUserRepository users,
    IOrganizationRepository organizations,
    ITournamentAdminRepository tournaments,
    ITournamentDrawRepository draws,
    ITournamentScheduleRepository schedules,
    ITournamentRegistrationRepository registrations,
    ICourtRepository courts,
    IComplexRepository complexes)
    : TournamentScheduleHandlerBase(currentUser, users, organizations, tournaments, draws, schedules, registrations, courts, complexes),
        IRequestHandler<GetTournamentScheduleQuery, Result<TournamentScheduleResponse>>
{
    public async Task<Result<TournamentScheduleResponse>> Handle(GetTournamentScheduleQuery request, CancellationToken cancellationToken)
    {
        var tournament = await Scope.LoadTournamentAsync(request.TournamentId, cancellationToken);
        if (tournament.IsFailure)
            return Result.Failure<TournamentScheduleResponse>(tournament.Error);

        var plan = await Scope.LoadPlanAsync(tournament.Value, cancellationToken);
        return plan.IsFailure
            ? Result.Failure<TournamentScheduleResponse>(plan.Error)
            : Result.Success(plan.Value.Current());
    }
}

/// <remarks>
/// Runs <see cref="MatchScheduler.Schedule"/> with the locked entries fixed (none when <c>KeepLocked</c> is false) and
/// replaces every stored entry with its result: unlocked entries are re-placed, and with <c>KeepLocked</c> false every
/// entry, now unlocked. <see cref="ZonarHub.Application.Features.TournamentDraws.TournamentDrawErrors.NotFound"/> when the
/// tournament has no draw.
/// </remarks>
public sealed class GenerateTournamentScheduleHandler(
    ICurrentUser currentUser,
    IUserRepository users,
    IOrganizationRepository organizations,
    ITournamentAdminRepository tournaments,
    ITournamentDrawRepository draws,
    ITournamentScheduleRepository schedules,
    ITournamentRegistrationRepository registrations,
    ICourtRepository courts,
    IComplexRepository complexes)
    : TournamentScheduleHandlerBase(currentUser, users, organizations, tournaments, draws, schedules, registrations, courts, complexes),
        IRequestHandler<GenerateTournamentScheduleCommand, Result<TournamentScheduleResponse>>
{
    public async Task<Result<TournamentScheduleResponse>> Handle(GenerateTournamentScheduleCommand request, CancellationToken cancellationToken)
    {
        var tournament = await Scope.LoadTournamentAsync(request.TournamentId, cancellationToken);
        if (tournament.IsFailure)
            return Result.Failure<TournamentScheduleResponse>(tournament.Error);

        var plan = await Scope.LoadPlanAsync(tournament.Value, cancellationToken);
        if (plan.IsFailure)
            return Result.Failure<TournamentScheduleResponse>(plan.Error);

        var locked = request.KeepLocked ? plan.Value.Entries.Where(entry => entry.Locked).ToList() : [];
        var schedule = MatchScheduler.Schedule(plan.Value.Request(locked));
        await Scope.Schedules.ReplaceEntriesAsync(tournament.Value.Id, schedule.Entries, cancellationToken);
        return Result.Success(TournamentScheduleWire.ToResponse(schedule.Entries, schedule.Unplaced));
    }
}

/// <remarks>
/// <see cref="ScheduleErrors.UnknownMatch"/> (404) for a match the draw does not have or a bye;
/// <see cref="ScheduleErrors.InvalidEntry"/> (400) for a missing or ineligible court, a date outside the tournament, a
/// malformed date or time, or an end (start plus the match duration) past midnight. The entry is stored with the
/// warnings of <see cref="MatchScheduler.Check"/> against the other stored entries: manual moves are allowed.
/// </remarks>
public sealed class UpdateTournamentScheduleEntryHandler(
    ICurrentUser currentUser,
    IUserRepository users,
    IOrganizationRepository organizations,
    ITournamentAdminRepository tournaments,
    ITournamentDrawRepository draws,
    ITournamentScheduleRepository schedules,
    ITournamentRegistrationRepository registrations,
    ICourtRepository courts,
    IComplexRepository complexes)
    : TournamentScheduleHandlerBase(currentUser, users, organizations, tournaments, draws, schedules, registrations, courts, complexes),
        IRequestHandler<UpdateTournamentScheduleEntryCommand, Result<TournamentScheduleEntryUpdateResponse>>
{
    private const int MinutesPerDay = 24 * 60;

    public async Task<Result<TournamentScheduleEntryUpdateResponse>> Handle(
        UpdateTournamentScheduleEntryCommand request,
        CancellationToken cancellationToken)
    {
        var tournament = await Scope.LoadTournamentAsync(request.TournamentId, cancellationToken);
        if (tournament.IsFailure)
            return Result.Failure<TournamentScheduleEntryUpdateResponse>(tournament.Error);

        var loaded = await Scope.LoadPlanAsync(tournament.Value, cancellationToken);
        if (loaded.IsFailure)
            return Result.Failure<TournamentScheduleEntryUpdateResponse>(loaded.Error);

        var plan = loaded.Value;
        if (!plan.Matches.Any(match => match.MatchId == request.MatchId))
            return Result.Failure<TournamentScheduleEntryUpdateResponse>(ScheduleErrors.UnknownMatch);

        var body = request.Body;
        var duration = plan.Tournament.MatchDurationMinutes;
        if (body?.CourtId is not { } courtId
            || plan.Courts.All(court => court.Id.Value != courtId)
            || !TournamentScheduleWire.TryParseDate(body.Date, out var date)
            || date < plan.Tournament.StartDate
            || date > plan.Tournament.EndDate
            || !TournamentScheduleWire.TryParseTime(body.Start, out var start)
            || start.Hour * 60 + start.Minute + duration >= MinutesPerDay)
            return Result.Failure<TournamentScheduleEntryUpdateResponse>(ScheduleErrors.InvalidEntry);

        var entry = new ScheduledMatch(request.MatchId, courtId, date, start, start.AddMinutes(duration), body.Locked);
        var warnings = MatchScheduler.Check(plan.Request(plan.Entries), entry);
        await Scope.Schedules.UpsertEntryAsync(plan.Tournament.Id, entry, cancellationToken);

        var stored = TournamentScheduleWire.ToResponse(entry);
        return Result.Success(new TournamentScheduleEntryUpdateResponse(
            stored.MatchId,
            stored.CourtId,
            stored.Date,
            stored.Start,
            stored.End,
            stored.Locked,
            warnings.Select(TournamentScheduleWire.Name).ToList()));
    }
}

/// <remarks>
/// Idempotent: a playable match without an entry is a success. <see cref="ScheduleErrors.UnknownMatch"/> for a match the
/// draw does not have or a bye; <see cref="ZonarHub.Application.Features.TournamentDraws.TournamentDrawErrors.NotFound"/>
/// when the tournament has no draw.
/// </remarks>
public sealed class DeleteTournamentScheduleEntryHandler(
    ICurrentUser currentUser,
    IUserRepository users,
    IOrganizationRepository organizations,
    ITournamentAdminRepository tournaments,
    ITournamentDrawRepository draws,
    ITournamentScheduleRepository schedules,
    ITournamentRegistrationRepository registrations,
    ICourtRepository courts,
    IComplexRepository complexes)
    : TournamentScheduleHandlerBase(currentUser, users, organizations, tournaments, draws, schedules, registrations, courts, complexes),
        IRequestHandler<DeleteTournamentScheduleEntryCommand, Result>
{
    public async Task<Result> Handle(DeleteTournamentScheduleEntryCommand request, CancellationToken cancellationToken)
    {
        var tournament = await Scope.LoadTournamentAsync(request.TournamentId, cancellationToken);
        if (tournament.IsFailure)
            return Result.Failure(tournament.Error);

        var plan = await Scope.LoadPlanAsync(tournament.Value, cancellationToken);
        if (plan.IsFailure)
            return Result.Failure(plan.Error);

        if (!plan.Value.Matches.Any(match => match.MatchId == request.MatchId))
            return Result.Failure(ScheduleErrors.UnknownMatch);

        await Scope.Schedules.DeleteEntryAsync(tournament.Value.Id, request.MatchId, cancellationToken);
        return Result.Success();
    }
}
