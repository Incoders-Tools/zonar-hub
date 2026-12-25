using ZonarHub.Domain.Scheduling;

namespace ZonarHub.Application.Abstractions;

/// <summary>
/// Store of a tournament's court slots and of the court and time of its draw matches (S2, S5 of
/// <c>match-scheduling.md</c>). Entries are keyed by tournament and draw match id. Reads do not filter by organization:
/// the caller resolves the tournament and applies the tenant rule first. Writes are last-write-wins.
/// </summary>
/// <remarks>
/// The draw store keeps the entries consistent with the draw: saving a draft deletes the entries whose match the new
/// structure no longer has (or that became a bye) and deleting the draft deletes them all, in the same transaction.
/// Recording a match result never changes them.
/// </remarks>
public interface ITournamentScheduleRepository
{
    /// <summary>The tournament's court slots ordered by date, start, then court id.</summary>
    Task<IReadOnlyList<CourtSlot>> ListSlotsAsync(Guid tournamentId, CancellationToken cancellationToken = default);

    /// <summary>Replaces every court slot of the tournament with <paramref name="slots"/> (an empty list clears them).</summary>
    Task ReplaceSlotsAsync(Guid tournamentId, IReadOnlyList<CourtSlot> slots, CancellationToken cancellationToken = default);

    /// <summary>The tournament's schedule entries ordered by date, start, then match id.</summary>
    Task<IReadOnlyList<ScheduledMatch>> ListEntriesAsync(Guid tournamentId, CancellationToken cancellationToken = default);

    /// <summary>Replaces every schedule entry of the tournament with <paramref name="entries"/> (one per match id).</summary>
    Task ReplaceEntriesAsync(Guid tournamentId, IReadOnlyList<ScheduledMatch> entries, CancellationToken cancellationToken = default);

    /// <summary>Inserts or replaces the entry of <see cref="ScheduledMatch.MatchId"/>.</summary>
    Task UpsertEntryAsync(Guid tournamentId, ScheduledMatch entry, CancellationToken cancellationToken = default);

    /// <summary>Deletes the entry of <paramref name="matchId"/>; nothing happens when it has none.</summary>
    Task DeleteEntryAsync(Guid tournamentId, string matchId, CancellationToken cancellationToken = default);
}
