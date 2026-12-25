using ZonarHub.Domain.Common;

namespace ZonarHub.Domain.Scheduling;

/// <summary>Errors of the match schedule: codes <c>schedule.{name}</c>, message keys <c>schedule.errors.{name}</c>.</summary>
public static class ScheduleErrors
{
    /// <summary>
    /// A court slot set the tournament cannot use: an unknown or ineligible court, a date outside the tournament, a start
    /// not before its end, overlapping slots of one court and date, a malformed value, or more than
    /// <see cref="CourtSlots.MaxSlots"/> slots.
    /// </summary>
    public static readonly Error InvalidSlots = Error.Validation("schedule.invalid_slots", "schedule.errors.invalid_slots");

    /// <summary>
    /// A manual entry the tournament cannot use: a missing or ineligible court, a date outside the tournament, a malformed
    /// date or time, or an end past midnight.
    /// </summary>
    public static readonly Error InvalidEntry = Error.Validation("schedule.invalid_entry", "schedule.errors.invalid_entry");

    /// <summary>The draw has no playable match with this id (unknown, or a bye).</summary>
    public static readonly Error UnknownMatch = Error.NotFound("schedule.unknown_match", "schedule.errors.unknown_match");
}
