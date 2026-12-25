using ZonarHub.Application.Abstractions;
using ZonarHub.Application.Features.TournamentDraws;
using ZonarHub.Application.Features.TournamentDraws.Courts;
using ZonarHub.Domain.Common;
using ZonarHub.Domain.Courts;
using ZonarHub.Domain.Organizations;
using ZonarHub.Domain.Registrations;
using ZonarHub.Domain.Scheduling;
using ZonarHub.Domain.Users;

namespace ZonarHub.Application.Features.TournamentSchedules;

/// <summary>
/// Shared steps of the admin schedule use cases: the tournament tenant rule of the draw endpoints, the tournament's
/// eligible courts (<see cref="TournamentDrawCourts"/>) and the <see cref="SchedulePlan"/> the engine runs on.
/// </summary>
internal sealed class TournamentScheduleScope
{
    private readonly TournamentDrawScope _draw;
    private readonly TournamentDrawCourts _courts;
    private readonly ITournamentDrawRepository _draws;
    private readonly ITournamentScheduleRepository _schedules;
    private readonly ITournamentRegistrationRepository _registrations;

    public TournamentScheduleScope(
        ICurrentUser currentUser,
        IUserRepository users,
        IOrganizationRepository organizations,
        ITournamentAdminRepository tournaments,
        ITournamentDrawRepository draws,
        ITournamentScheduleRepository schedules,
        ITournamentRegistrationRepository registrations,
        ICourtRepository courts,
        IComplexRepository complexes)
    {
        _draw = new TournamentDrawScope(currentUser, users, organizations, tournaments);
        _courts = new TournamentDrawCourts(courts, complexes);
        _draws = draws;
        _schedules = schedules;
        _registrations = registrations;
    }

    public ITournamentScheduleRepository Schedules => _schedules;

    /// <inheritdoc cref="TournamentDrawScope.LoadTournamentAsync"/>
    public Task<Result<TournamentAdminDto>> LoadTournamentAsync(Guid tournamentId, CancellationToken cancellationToken) =>
        _draw.LoadTournamentAsync(tournamentId, cancellationToken);

    /// <summary>The courts the tournament's matches can be played on, ordered by name (D13 of the draw).</summary>
    public Task<IReadOnlyList<Court>> EligibleCourtsAsync(TournamentAdminDto tournament, CancellationToken cancellationToken) =>
        _courts.ListAsync(tournament, cancellationToken);

    /// <summary>
    /// The stored slots of the tournament's eligible courts and days, ordered by date, start and court name (the
    /// scheduler's tie-break between equal starts).
    /// </summary>
    public async Task<IReadOnlyList<CourtSlot>> SlotsAsync(
        TournamentAdminDto tournament,
        IReadOnlyList<Court> courts,
        CancellationToken cancellationToken)
    {
        var position = courts
            .Select((court, index) => (court.Id.Value, Index: index))
            .ToDictionary(item => item.Value, item => item.Index);
        var stored = await _schedules.ListSlotsAsync(tournament.Id, cancellationToken);
        return stored
            .Where(slot => position.ContainsKey(slot.CourtId) && slot.Date >= tournament.StartDate && slot.Date <= tournament.EndDate)
            .OrderBy(slot => slot.Date)
            .ThenBy(slot => slot.Start)
            .ThenBy(slot => position[slot.CourtId])
            .ToList();
    }

    /// <summary>
    /// Everything the scheduler needs for <paramref name="tournament"/>: the playable matches of its draw (resolved with
    /// its results), its slots, its stored entries of playable matches (entries of matches the draw no longer has are
    /// ignored), the duration and each imported participant's registration availability.
    /// <see cref="TournamentDrawErrors.NotFound"/> when the tournament has no draw.
    /// </summary>
    public async Task<Result<SchedulePlan>> LoadPlanAsync(TournamentAdminDto tournament, CancellationToken cancellationToken)
    {
        var snapshot = await _draws.GetByTournamentIdAsync(tournament.Id, cancellationToken);
        if (snapshot is null)
            return Result.Failure<SchedulePlan>(TournamentDrawErrors.NotFound);

        var structure = snapshot.Draw.Structure;
        var resolved = TournamentDrawScope.Resolve(
            structure, TournamentDrawScope.CurrentResults(structure, snapshot.Results), snapshot.Draw.Scoring);
        var matches = DrawSchedule.Matches(resolved);
        var playable = matches.Select(match => match.MatchId).ToHashSet(StringComparer.Ordinal);

        var courts = await EligibleCourtsAsync(tournament, cancellationToken);
        var slots = await SlotsAsync(tournament, courts, cancellationToken);
        var entries = (await _schedules.ListEntriesAsync(tournament.Id, cancellationToken))
            .Where(entry => playable.Contains(entry.MatchId))
            .ToList();

        return Result.Success(new SchedulePlan(
            tournament,
            matches,
            slots,
            entries,
            courts,
            await AvailabilityAsync(tournament.Id, structure.Participants, cancellationToken)));
    }

    /// <summary>
    /// Availability by draw participant id, read from the registration each participant was imported from. Participants
    /// without a registration id (older drafts), whose registration is gone, or that declared none are absent: they
    /// can always play.
    /// </summary>
    private async Task<IReadOnlyDictionary<string, RegistrationAvailability>> AvailabilityAsync(
        Guid tournamentId,
        IReadOnlyList<ZonarHub.Domain.Draws.DrawParticipant> participants,
        CancellationToken cancellationToken)
    {
        if (!participants.Any(participant => participant.RegistrationId is not null))
            return new Dictionary<string, RegistrationAvailability>();

        var byRegistration = (await _registrations.ListByTournamentAsync(tournamentId, cancellationToken: cancellationToken))
            .Where(details => details.Registration.Availability is not null)
            .ToDictionary(details => details.Registration.Id.Value, details => details.Registration.Availability!);

        return participants
            .Where(participant => participant.RegistrationId is { } id && byRegistration.ContainsKey(id))
            .ToDictionary(participant => participant.Id, participant => byRegistration[participant.RegistrationId!.Value], StringComparer.Ordinal);
    }
}

/// <summary>A tournament's draw as scheduler input, with its slots and stored entries.</summary>
/// <param name="Courts">Eligible courts of the tournament, ordered by name.</param>
internal sealed record SchedulePlan(
    TournamentAdminDto Tournament,
    IReadOnlyList<SchedulableMatch> Matches,
    IReadOnlyList<CourtSlot> Slots,
    IReadOnlyList<ScheduledMatch> Entries,
    IReadOnlyList<Court> Courts,
    IReadOnlyDictionary<string, RegistrationAvailability> Availability)
{
    /// <summary>The engine request with <paramref name="fixedEntries"/> kept as they are.</summary>
    public ScheduleRequest Request(IReadOnlyList<ScheduledMatch> fixedEntries) =>
        new(Matches, Slots, Tournament.MatchDurationMinutes, fixedEntries, Availability);

    /// <summary>
    /// The stored entries (in the engine's order), with the matches the engine cannot place around them. The dry run's
    /// own placements are never part of the response: nothing is stored by a read.
    /// </summary>
    public TournamentScheduleResponse Current()
    {
        var dryRun = MatchScheduler.Schedule(Request(Entries));
        var stored = Entries.Select(entry => entry.MatchId).ToHashSet(StringComparer.Ordinal);
        return TournamentScheduleWire.ToResponse(dryRun.Entries.Where(entry => stored.Contains(entry.MatchId)), dryRun.Unplaced);
    }
}
