namespace ZonarHub.Domain.Plans;

/// <summary>
/// The monthly tournament limit of a <see cref="Plan"/>. A tournament occupies every calendar month its dates touch
/// (start to end, both included). A tournament fits when, in each of its months, the other tournaments that occupy
/// that month stay below the plan's limit; an unlimited plan fits everything.
/// </summary>
public static class PlanMonthLimit
{
    /// <summary>
    /// True when a tournament from <paramref name="start"/> to <paramref name="end"/> fits the plan next to
    /// <paramref name="others"/>: the date ranges of the organization's other non-cancelled tournaments.
    /// </summary>
    public static bool Allows(
        Plan plan,
        DateOnly start,
        DateOnly end,
        IEnumerable<(DateOnly Start, DateOnly End)> others)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(others);

        if (plan.MaxTournamentsPerMonth is not { } max)
        {
            return true;
        }

        var occupied = MonthsOf(start, end).ToDictionary(month => month, _ => 0);
        foreach (var other in others)
        {
            foreach (var month in MonthsOf(other.Start, other.End))
            {
                if (occupied.TryGetValue(month, out var count))
                {
                    occupied[month] = count + 1;
                }
            }
        }

        return occupied.Values.All(count => count < max);
    }

    /// <summary>
    /// Every calendar month from <paramref name="start"/> to <paramref name="end"/>, as year * 12 + month index; none when
    /// the end is before the start.
    /// </summary>
    private static IEnumerable<int> MonthsOf(DateOnly start, DateOnly end)
    {
        for (var month = MonthIndex(start); month <= MonthIndex(end); month++)
        {
            yield return month;
        }
    }

    private static int MonthIndex(DateOnly date) => (date.Year * 12) + date.Month - 1;
}
