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

    /// <summary>Goals of the home side (goals draws); null for sets and while none are recorded.</summary>
    public int? HomeGoals { get; set; }

    public int? AwayGoals { get; set; }

    /// <summary>Penalties of the home side deciding a level knockout match (goals draws); null otherwise.</summary>
    public int? HomePenalties { get; set; }

    public int? AwayPenalties { get; set; }

    public Guid? CourtId { get; set; }

    public string? CourtName { get; set; }

    public DateTime? ScheduledAtUtc { get; set; }

    public DateTime? StartedAtUtc { get; set; }

    public DateTime? FinishedAtUtc { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    public DateTime UpdatedAtUtc { get; set; }

    /// <summary>Channel the result came from (<c>admin</c>, <c>whatsapp</c>, <c>api</c>, <c>audio</c>, <c>other</c>); null before T2.</summary>
    public string? OriginChannel { get; set; }

    /// <summary>Admin user who recorded the result.</summary>
    public Guid? OriginUserId { get; set; }

    /// <summary>API key that recorded the result.</summary>
    public Guid? OriginApiKeyId { get; set; }

    /// <summary>External reference sent by the integration.</summary>
    public string? OriginReference { get; set; }

    /// <summary>Who reported the result to the integration.</summary>
    public string? OriginReportedBy { get; set; }
}
