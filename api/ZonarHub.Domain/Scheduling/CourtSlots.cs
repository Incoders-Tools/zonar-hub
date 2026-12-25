using ZonarHub.Domain.Common;

namespace ZonarHub.Domain.Scheduling;

/// <summary>Rules of a tournament's court slot set (S2: "Franjas por torneo").</summary>
public static class CourtSlots
{
    /// <summary>Most slots of one tournament.</summary>
    public const int MaxSlots = 500;

    /// <summary>
    /// Validates a whole slot set: at most <see cref="MaxSlots"/>, each on an eligible court, on a tournament day
    /// (<paramref name="startDate"/>..<paramref name="endDate"/>, inclusive), starting before it ends, and no two slots
    /// of one court and date overlapping (touching ends are allowed). Any failure is
    /// <see cref="ScheduleErrors.InvalidSlots"/>. The valid set is returned ordered by date and start, keeping the given
    /// order otherwise (the scheduler prefers the earlier slot between equal starts).
    /// </summary>
    public static Result<IReadOnlyList<CourtSlot>> Validate(
        IReadOnlyList<CourtSlot?> slots,
        IReadOnlySet<Guid> eligibleCourtIds,
        DateOnly startDate,
        DateOnly endDate)
    {
        ArgumentNullException.ThrowIfNull(slots);
        ArgumentNullException.ThrowIfNull(eligibleCourtIds);

        if (slots.Count > MaxSlots)
            return Invalid();

        if (slots.Any(slot => slot is null
                || !eligibleCourtIds.Contains(slot.CourtId)
                || slot.Date < startDate
                || slot.Date > endDate
                || slot.Start >= slot.End))
            return Invalid();

        var ordered = slots
            .Select((slot, index) => (Slot: slot!, Index: index))
            .OrderBy(item => item.Slot.Date)
            .ThenBy(item => item.Slot.Start)
            .ThenBy(item => item.Index)
            .Select(item => item.Slot)
            .ToList();

        var overlapping = ordered
            .GroupBy(slot => (slot.CourtId, slot.Date))
            .Any(group => group.Zip(group.Skip(1), (previous, next) => next.Start < previous.End).Any(overlaps => overlaps));

        return overlapping ? Invalid() : Result.Success<IReadOnlyList<CourtSlot>>(ordered);

        static Result<IReadOnlyList<CourtSlot>> Invalid() => Result.Failure<IReadOnlyList<CourtSlot>>(ScheduleErrors.InvalidSlots);
    }
}
