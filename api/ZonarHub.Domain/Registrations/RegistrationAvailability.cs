using ZonarHub.Domain.Common;

namespace ZonarHub.Domain.Registrations;

/// <summary>What the windows of a <see cref="RegistrationAvailability"/> mean.</summary>
public enum AvailabilityKind
{
    /// <summary>The participants can play in the windows.</summary>
    Available = 1,

    /// <summary>The participants cannot play in the windows.</summary>
    Unavailable = 2,
}

/// <summary>A time range of one tournament day; <see cref="Start"/> comes before <see cref="End"/>.</summary>
public sealed record AvailabilityWindow(DateOnly Date, TimeOnly Start, TimeOnly End);

/// <summary>
/// When the participants of a registration can (or cannot) play, captured on registration for the match scheduler
/// (S5 of <c>registration-and-admin-polish.md</c>, T3 of <c>match-scheduling.md</c>).
/// </summary>
public sealed record RegistrationAvailability
{
    /// <summary>Most windows of one registration.</summary>
    public const int MaxWindows = 20;

    private RegistrationAvailability(AvailabilityKind kind, IReadOnlyList<AvailabilityWindow> windows)
    {
        Kind = kind;
        Windows = windows;
    }

    public AvailabilityKind Kind { get; }

    /// <summary>Windows ordered by date, then start.</summary>
    public IReadOnlyList<AvailabilityWindow> Windows { get; }

    /// <summary>
    /// Validates the windows against the tournament's days (<paramref name="startDate"/>..<paramref name="endDate"/>, both
    /// inclusive): a known kind, at most <see cref="MaxWindows"/> windows, each inside the tournament and starting before
    /// it ends, and no two windows of one date overlapping (touching ends are allowed). Any failure is
    /// <see cref="RegistrationErrors.InvalidAvailability"/>.
    /// </summary>
    public static Result<RegistrationAvailability> Create(
        AvailabilityKind kind,
        IReadOnlyList<AvailabilityWindow> windows,
        DateOnly startDate,
        DateOnly endDate)
    {
        if (!Enum.IsDefined(kind) || windows is null || windows.Count > MaxWindows)
            return Invalid();

        if (windows.Any(w => w is null || w.Date < startDate || w.Date > endDate || w.Start >= w.End))
            return Invalid();

        var ordered = windows.OrderBy(w => w.Date).ThenBy(w => w.Start).ToList();
        for (var i = 1; i < ordered.Count; i++)
        {
            if (ordered[i].Date == ordered[i - 1].Date && ordered[i].Start < ordered[i - 1].End)
                return Invalid();
        }

        return Result.Success(new RegistrationAvailability(kind, ordered));

        static Result<RegistrationAvailability> Invalid() => Result.Failure<RegistrationAvailability>(RegistrationErrors.InvalidAvailability);
    }

    /// <summary>Rebuilds stored availability without validating it again.</summary>
    public static RegistrationAvailability Reconstitute(AvailabilityKind kind, IReadOnlyList<AvailabilityWindow> windows) =>
        new(kind, windows.OrderBy(w => w.Date).ThenBy(w => w.Start).ToList());
}
