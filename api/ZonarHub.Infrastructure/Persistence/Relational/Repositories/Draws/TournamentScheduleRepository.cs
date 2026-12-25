using Microsoft.EntityFrameworkCore;
using ZonarHub.Application.Abstractions;
using ZonarHub.Domain.Scheduling;
using ZonarHub.Infrastructure.Persistence.Relational.Rows;

namespace ZonarHub.Infrastructure.Persistence.Relational.Repositories.Draws;

/// <summary>
/// EF Core store of a tournament's court slots (<c>tournament_court_slots</c>) and match schedule entries
/// (<c>tournament_match_schedules</c>). Each write is one <see cref="DbContext.SaveChangesAsync(CancellationToken)"/>
/// (one transaction); entities a write tracks are detached when it ends, so the request's shared context keeps none.
/// Times are the tournament's local wall-clock times; <c>updated_at_utc</c> is UTC.
/// </summary>
internal sealed class TournamentScheduleRepository(ZonarHubDbContext context, IClock clock) : ITournamentScheduleRepository
{
    public async Task<IReadOnlyList<CourtSlot>> ListSlotsAsync(Guid tournamentId, CancellationToken cancellationToken = default)
    {
        var rows = await context.TournamentCourtSlots.AsNoTracking()
            .Where(slot => slot.TournamentId == tournamentId)
            .OrderBy(slot => slot.Date).ThenBy(slot => slot.StartTime).ThenBy(slot => slot.CourtId)
            .ToListAsync(cancellationToken);

        return rows.Select(row => new CourtSlot(row.CourtId, row.Date, row.StartTime, row.EndTime)).ToList();
    }

    public async Task ReplaceSlotsAsync(Guid tournamentId, IReadOnlyList<CourtSlot> slots, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(slots);

        var stored = await context.TournamentCourtSlots
            .Where(slot => slot.TournamentId == tournamentId)
            .ToListAsync(cancellationToken);
        var added = slots
            .Select(slot => new TournamentCourtSlotRow
            {
                Id = Guid.NewGuid(),
                TournamentId = tournamentId,
                CourtId = slot.CourtId,
                Date = slot.Date,
                StartTime = slot.Start,
                EndTime = slot.End,
            })
            .ToList();

        context.TournamentCourtSlots.RemoveRange(stored);
        context.TournamentCourtSlots.AddRange(added);
        await SaveAsync(cancellationToken, [.. stored, .. added]);
    }

    public async Task<IReadOnlyList<ScheduledMatch>> ListEntriesAsync(Guid tournamentId, CancellationToken cancellationToken = default)
    {
        var rows = await context.TournamentMatchSchedules.AsNoTracking()
            .Where(entry => entry.TournamentId == tournamentId)
            .OrderBy(entry => entry.Date).ThenBy(entry => entry.StartTime).ThenBy(entry => entry.MatchId)
            .ToListAsync(cancellationToken);

        return rows.Select(ToEntry).ToList();
    }

    /// <summary>Updates the entries of matches kept, deletes the others and inserts the new ones, in one save.</summary>
    public async Task ReplaceEntriesAsync(Guid tournamentId, IReadOnlyList<ScheduledMatch> entries, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(entries);

        var now = Utc(clock.UtcNow);
        var stored = (await context.TournamentMatchSchedules
                .Where(entry => entry.TournamentId == tournamentId)
                .ToListAsync(cancellationToken))
            .ToDictionary(entry => entry.MatchId, StringComparer.Ordinal);
        var wanted = entries.ToDictionary(entry => entry.MatchId, StringComparer.Ordinal);
        var tracked = new List<object>(stored.Values);

        context.TournamentMatchSchedules.RemoveRange(stored.Values.Where(row => !wanted.ContainsKey(row.MatchId)));
        foreach (var entry in wanted.Values)
        {
            if (stored.TryGetValue(entry.MatchId, out var row))
            {
                Apply(row, entry, now);
                continue;
            }

            var added = Apply(new TournamentMatchScheduleRow { TournamentId = tournamentId, MatchId = entry.MatchId }, entry, now);
            context.TournamentMatchSchedules.Add(added);
            tracked.Add(added);
        }

        await SaveAsync(cancellationToken, [.. tracked]);
    }

    public async Task UpsertEntryAsync(Guid tournamentId, ScheduledMatch entry, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(entry);

        var row = await context.TournamentMatchSchedules.FirstOrDefaultAsync(
            stored => stored.TournamentId == tournamentId && stored.MatchId == entry.MatchId,
            cancellationToken);
        if (row is null)
        {
            row = new TournamentMatchScheduleRow { TournamentId = tournamentId, MatchId = entry.MatchId };
            context.TournamentMatchSchedules.Add(row);
        }

        Apply(row, entry, Utc(clock.UtcNow));
        await SaveAsync(cancellationToken, row);
    }

    public Task DeleteEntryAsync(Guid tournamentId, string matchId, CancellationToken cancellationToken = default) =>
        context.TournamentMatchSchedules
            .Where(entry => entry.TournamentId == tournamentId && entry.MatchId == matchId)
            .ExecuteDeleteAsync(cancellationToken);

    private static TournamentMatchScheduleRow Apply(TournamentMatchScheduleRow row, ScheduledMatch entry, DateTime nowUtc)
    {
        row.CourtId = entry.CourtId;
        row.Date = entry.Date;
        row.StartTime = entry.Start;
        row.EndTime = entry.End;
        row.Locked = entry.Locked;
        row.UpdatedAtUtc = nowUtc;
        return row;
    }

    private static ScheduledMatch ToEntry(TournamentMatchScheduleRow row) =>
        new(row.MatchId, row.CourtId, row.Date, row.StartTime, row.EndTime, row.Locked);

    private async Task SaveAsync(CancellationToken cancellationToken, params object[] entities)
    {
        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        finally
        {
            foreach (var entity in entities)
                context.Entry(entity).State = EntityState.Detached;
        }
    }

    /// <summary>A UTC time truncated to microseconds, the precision the stored value keeps.</summary>
    private static DateTime Utc(DateTime value)
    {
        var utc = value.Kind == DateTimeKind.Local ? value.ToUniversalTime() : DateTime.SpecifyKind(value, DateTimeKind.Utc);
        return utc.AddTicks(-(utc.Ticks % TimeSpan.TicksPerMicrosecond));
    }
}
