using System.Text.Json;

namespace ZonarHub.Infrastructure.Persistence.Relational.Rows;

/// <summary>
/// Row of <c>tournament_draws</c>: the draw of a tournament; JSON documents are stored as text.
/// </summary>
public sealed class TournamentDrawRow
{
    public Guid Id { get; set; }

    public Guid TournamentId { get; set; }

    public Guid OrganizationId { get; set; }

    public string Status { get; set; } = string.Empty;

    public string Format { get; set; } = string.Empty;

    public string ParticipationFormat { get; set; } = string.Empty;

    public string RandomizationMode { get; set; } = string.Empty;

    public string Seed { get; set; } = string.Empty;

    public JsonElement Options { get; set; }

    public JsonElement Request { get; set; }

    public JsonElement Structure { get; set; }

    public DateTime? PublishedAtUtc { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    public DateTime UpdatedAtUtc { get; set; }

    /// <summary>Optimistic concurrency token; the API increments it on every change.</summary>
    public int Revision { get; set; }
}
