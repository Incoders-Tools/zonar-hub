using System.Text.Json;

namespace ZonarHub.Infrastructure.Persistence.Relational.Rows;

/// <summary>
/// Row of <c>tournament_draw_match_results</c>: a recorded result of a draw match.
/// </summary>
public sealed class TournamentDrawMatchResultRow
{
    public Guid DrawId { get; set; }

    public string MatchId { get; set; } = string.Empty;

    public string Status { get; set; } = string.Empty;

    public JsonElement Sets { get; set; }

    public string? WinnerSide { get; set; }

    public Guid? CourtId { get; set; }

    public string? CourtName { get; set; }

    public DateTime? ScheduledAtUtc { get; set; }

    public DateTime? StartedAtUtc { get; set; }

    public DateTime? FinishedAtUtc { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    public DateTime UpdatedAtUtc { get; set; }
}
