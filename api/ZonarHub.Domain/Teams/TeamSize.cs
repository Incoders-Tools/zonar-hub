namespace ZonarHub.Domain.Teams;

/// <summary>
/// The team size of a teams tournament (S4 of teams): <c>teamMinMembers</c> and <c>teamMaxMembers</c>, each optional,
/// from 1 to <see cref="Team.MaxMembers"/>, the minimum not above the maximum.
/// </summary>
public static class TeamSize
{
    /// <summary>Smallest bound a tournament may set.</summary>
    public const int MinLimit = 1;

    /// <summary>True when each given bound is from <see cref="MinLimit"/> to <see cref="Team.MaxMembers"/> and min ≤ max.</summary>
    public static bool IsValid(int? min, int? max) =>
        min is null or (>= MinLimit and <= Team.MaxMembers)
        && max is null or (>= MinLimit and <= Team.MaxMembers)
        && !(min > max);

    /// <summary>True when <paramref name="count"/> members fit the bounds; a missing bound does not restrict.</summary>
    public static bool Allows(int? min, int? max, int count) => !(count < min) && !(count > max);
}
