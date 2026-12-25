namespace ZonarHub.Infrastructure.Persistence.Relational.Rows;

/// <summary>
/// Row of <c>tournament_court_slots</c>: a time range of one tournament day in which a court can host matches.
/// </summary>
public sealed class TournamentCourtSlotRow
{
    public Guid Id { get; set; }

    public Guid TournamentId { get; set; }

    public Guid CourtId { get; set; }

    public DateOnly Date { get; set; }

    /// <summary>Tournament-local start; before <see cref="EndTime"/>.</summary>
    public TimeOnly StartTime { get; set; }

    public TimeOnly EndTime { get; set; }
}
