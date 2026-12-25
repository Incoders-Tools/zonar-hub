namespace ZonarHub.Infrastructure.Persistence.Relational.Rows;

/// <summary>
/// Row of <c>tournament_match_schedules</c>: the court and time of one draw match (key: tournament and match id).
/// </summary>
public sealed class TournamentMatchScheduleRow
{
    public Guid TournamentId { get; set; }

    /// <summary>Draw-local match id (e.g. <c>KO-R1-M3</c>).</summary>
    public string MatchId { get; set; } = string.Empty;

    public Guid CourtId { get; set; }

    public DateOnly Date { get; set; }

    /// <summary>Tournament-local start; the end is the start plus the match duration it was placed with.</summary>
    public TimeOnly StartTime { get; set; }

    public TimeOnly EndTime { get; set; }

    /// <summary>Kept where it is when the schedule is generated again.</summary>
    public bool Locked { get; set; }

    public DateTime UpdatedAtUtc { get; set; }
}
