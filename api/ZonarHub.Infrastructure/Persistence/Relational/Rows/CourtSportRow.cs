namespace ZonarHub.Infrastructure.Persistence.Relational.Rows;

/// <summary>
/// Row of <c>court_sports</c>: a sport playable on a court.
/// </summary>
public sealed class CourtSportRow
{
    public Guid CourtId { get; set; }

    public Guid SportId { get; set; }
}
