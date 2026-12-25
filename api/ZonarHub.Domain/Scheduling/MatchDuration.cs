namespace ZonarHub.Domain.Scheduling;

/// <summary>Fixed duration of every match of a tournament, in minutes (S3: "Duración fija por partido").</summary>
public static class MatchDuration
{
    public const int MinMinutes = 15;
    public const int MaxMinutes = 300;
    public const int DefaultMinutes = 90;

    /// <summary>Whether <paramref name="minutes"/> is between <see cref="MinMinutes"/> and <see cref="MaxMinutes"/>.</summary>
    public static bool IsValid(int minutes) => minutes is >= MinMinutes and <= MaxMinutes;
}
