using System.Globalization;
using ZonarHub.Application.Features.TournamentRegistrations;
using ZonarHub.Domain.Scheduling;

namespace ZonarHub.Application.Features.TournamentSchedules;

/// <summary>Body of <c>PUT /api/admin/tournaments/{tournamentId}/schedule/slots</c>: the whole new slot set.</summary>
/// <param name="Items">At most 500 slots; an empty list clears them.</param>
public sealed record TournamentCourtSlotsBody(IReadOnlyList<TournamentCourtSlotBody?>? Items);

/// <summary>A court slot to store.</summary>
/// <param name="CourtId">One of the tournament's courts (<c>GET …/draw/courts</c>).</param>
/// <param name="Date">Tournament day, <c>YYYY-MM-DD</c>.</param>
/// <param name="Start">Local start, <c>HH:mm</c> (24 h); before <paramref name="End"/>.</param>
/// <param name="End">Local end, <c>HH:mm</c> (24 h).</param>
public sealed record TournamentCourtSlotBody(Guid? CourtId, string? Date, string? Start, string? End);

/// <summary>The tournament's court slots ordered by date, start and court name.</summary>
public sealed record TournamentCourtSlotsResponse(IReadOnlyList<TournamentCourtSlotResponse> Items);

/// <summary>A stored court slot: <c>YYYY-MM-DD</c> date and <c>HH:mm</c> times.</summary>
public sealed record TournamentCourtSlotResponse(Guid CourtId, string Date, string Start, string End);

/// <summary>Body of <c>POST /api/admin/tournaments/{tournamentId}/schedule/generate</c>.</summary>
/// <param name="KeepLocked">Keep the locked entries where they are (default true); false re-places every match.</param>
public sealed record GenerateTournamentScheduleBody(bool KeepLocked = true);

/// <summary>Body of <c>PUT /api/admin/tournaments/{tournamentId}/schedule/matches/{matchId}</c>.</summary>
/// <param name="CourtId">One of the tournament's courts (<c>GET …/draw/courts</c>).</param>
/// <param name="Date">Tournament day, <c>YYYY-MM-DD</c>.</param>
/// <param name="Start">Local start, <c>HH:mm</c>; the end is the start plus the tournament's match duration.</param>
/// <param name="Locked">Keep the entry when the schedule is generated again.</param>
public sealed record TournamentScheduleEntryBody(Guid? CourtId, string? Date, string? Start, bool Locked = false);

/// <summary>The schedule: every entry and the matches the scheduler cannot place.</summary>
/// <param name="Items">Entries ordered by date, start, then match order.</param>
/// <param name="Unplaced">Matches without an entry that cannot be placed around the stored entries, in match order.</param>
public sealed record TournamentScheduleResponse(
    IReadOnlyList<TournamentScheduleEntryResponse> Items,
    IReadOnlyList<TournamentUnplacedMatchResponse> Unplaced);

/// <summary>A match on a court: <c>YYYY-MM-DD</c> date and <c>HH:mm</c> times.</summary>
public sealed record TournamentScheduleEntryResponse(
    string MatchId,
    Guid CourtId,
    string Date,
    string Start,
    string End,
    bool Locked);

/// <summary>A match the scheduler could not place.</summary>
/// <param name="Reason"><c>no_slot</c>, <c>participant_unavailable</c> or <c>waiting_for_previous_round</c>.</param>
public sealed record TournamentUnplacedMatchResponse(string MatchId, string Reason);

/// <summary>A manually placed entry and what it breaks (the move is stored anyway).</summary>
/// <param name="Warnings">
/// <c>court_busy</c>, <c>outside_slot</c>, <c>participant_unavailable</c>, <c>participant_busy</c>,
/// <c>before_previous_round</c>, in that order; empty when the entry breaks nothing.
/// </param>
public sealed record TournamentScheduleEntryUpdateResponse(
    string MatchId,
    Guid CourtId,
    string Date,
    string Start,
    string End,
    bool Locked,
    IReadOnlyList<string> Warnings);

/// <summary>Wire spelling of the schedule values; dates and times reuse the registration availability formats.</summary>
public static class TournamentScheduleWire
{
    private static readonly Dictionary<UnplacedReason, string> Reasons = new()
    {
        [UnplacedReason.NoSlot] = "no_slot",
        [UnplacedReason.ParticipantUnavailable] = "participant_unavailable",
        [UnplacedReason.WaitingForPreviousRound] = "waiting_for_previous_round",
    };

    private static readonly Dictionary<ScheduleWarning, string> Warnings = new()
    {
        [ScheduleWarning.CourtBusy] = "court_busy",
        [ScheduleWarning.OutsideSlot] = "outside_slot",
        [ScheduleWarning.ParticipantUnavailable] = "participant_unavailable",
        [ScheduleWarning.ParticipantBusy] = "participant_busy",
        [ScheduleWarning.BeforePreviousRound] = "before_previous_round",
    };

    public static string Name(UnplacedReason reason) => Reasons[reason];

    public static string Name(ScheduleWarning warning) => Warnings[warning];

    public static string Date(DateOnly date) =>
        date.ToString(RegistrationAvailabilityContract.DateFormat, CultureInfo.InvariantCulture);

    public static string Time(TimeOnly time) =>
        time.ToString(RegistrationAvailabilityContract.TimeFormat, CultureInfo.InvariantCulture);

    /// <summary>An exact <c>YYYY-MM-DD</c> date.</summary>
    public static bool TryParseDate(string? value, out DateOnly date) =>
        DateOnly.TryParseExact(value, RegistrationAvailabilityContract.DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out date);

    /// <summary>An exact <c>HH:mm</c> time.</summary>
    public static bool TryParseTime(string? value, out TimeOnly time) =>
        TimeOnly.TryParseExact(value, RegistrationAvailabilityContract.TimeFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out time);

    public static TournamentCourtSlotResponse ToResponse(CourtSlot slot) =>
        new(slot.CourtId, Date(slot.Date), Time(slot.Start), Time(slot.End));

    public static TournamentScheduleEntryResponse ToResponse(ScheduledMatch entry) =>
        new(entry.MatchId, entry.CourtId, Date(entry.Date), Time(entry.Start), Time(entry.End), entry.Locked);

    public static TournamentScheduleResponse ToResponse(IEnumerable<ScheduledMatch> entries, IEnumerable<UnplacedMatch> unplaced) =>
        new(
            entries.Select(ToResponse).ToList(),
            unplaced.Select(match => new TournamentUnplacedMatchResponse(match.MatchId, Name(match.Reason))).ToList());
}
