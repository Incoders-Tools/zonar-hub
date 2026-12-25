using ZonarHub.Domain.Registrations;

namespace ZonarHub.Domain.Scheduling;

/// <summary>
/// A time range in which a court of the tournament can host matches (S2 of <c>match-scheduling.md</c>): one court, one
/// tournament day, <see cref="Start"/> before <see cref="End"/>. Times are the tournament's local wall-clock times.
/// </summary>
public sealed record CourtSlot(Guid CourtId, DateOnly Date, TimeOnly Start, TimeOnly End);

/// <summary>
/// A match placed on a court at a time: <see cref="End"/> is <see cref="Start"/> plus the match duration it was placed
/// with. A <see cref="Locked"/> entry is kept by the scheduler and blocks its court and participants.
/// </summary>
public sealed record ScheduledMatch(
    string MatchId,
    Guid CourtId,
    DateOnly Date,
    TimeOnly Start,
    TimeOnly End,
    bool Locked = false);

/// <summary>
/// A playable match to schedule, in playing order (phase, then round, then match number).
/// </summary>
/// <param name="FeederMatchIds">Matches that must end before this one starts (previous rounds feeding it).</param>
/// <param name="ParticipantIds">Draw participant ids known to play it (none while a knockout slot is unresolved).</param>
public sealed record SchedulableMatch(
    string MatchId,
    IReadOnlyList<string> FeederMatchIds,
    IReadOnlyList<string> ParticipantIds);

/// <summary>Input of <see cref="MatchScheduler"/>.</summary>
/// <param name="Matches">Matches to place, in playing order; byes are never part of it.</param>
/// <param name="Slots">Court slots; among starts at the same time, the earlier slot in this list wins.</param>
/// <param name="DurationMinutes">Duration of every placed match (<see cref="MatchDuration"/>).</param>
/// <param name="Fixed">Entries kept as they are (locked entries, or every stored entry for a dry run).</param>
/// <param name="Availability">Availability by draw participant id; a participant without one can always play.</param>
public sealed record ScheduleRequest(
    IReadOnlyList<SchedulableMatch> Matches,
    IReadOnlyList<CourtSlot> Slots,
    int DurationMinutes,
    IReadOnlyList<ScheduledMatch>? Fixed = null,
    IReadOnlyDictionary<string, RegistrationAvailability>? Availability = null);

/// <summary>Why the scheduler left a match without a court and time.</summary>
public enum UnplacedReason
{
    /// <summary>No free court slot fits the match after its previous round.</summary>
    NoSlot = 1,

    /// <summary>Free court time exists, but never when every known participant is available.</summary>
    ParticipantUnavailable = 2,

    /// <summary>A match feeding it has no court and time, so it cannot be placed after it.</summary>
    WaitingForPreviousRound = 3,
}

/// <summary>A match the scheduler could not place.</summary>
public sealed record UnplacedMatch(string MatchId, UnplacedReason Reason);

/// <summary>
/// Output of <see cref="MatchScheduler.Schedule"/>: every entry (fixed ones included) ordered by date, start and match
/// order, and the matches left unplaced in match order.
/// </summary>
public sealed record ScheduleResult(IReadOnlyList<ScheduledMatch> Entries, IReadOnlyList<UnplacedMatch> Unplaced);

/// <summary>What a manually placed entry breaks (<see cref="MatchScheduler.Check"/>); a move is allowed anyway.</summary>
public enum ScheduleWarning
{
    /// <summary>Another entry uses the court at an overlapping time.</summary>
    CourtBusy = 1,

    /// <summary>The entry is not inside a court slot of its court and date.</summary>
    OutsideSlot = 2,

    /// <summary>A known participant is not available then.</summary>
    ParticipantUnavailable = 3,

    /// <summary>A known participant plays another entry at an overlapping time.</summary>
    ParticipantBusy = 4,

    /// <summary>A match feeding it ends after the entry starts.</summary>
    BeforePreviousRound = 5,
}
