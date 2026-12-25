using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using ZonarHub.Application.Abstractions;
using ZonarHub.Application.Features.TournamentDraws;
using ZonarHub.Domain.Draws.Results;
using ZonarHub.Infrastructure.Persistence.Relational.Rows;

namespace ZonarHub.Infrastructure.Persistence.Relational.Repositories.Draws;

/// <summary>
/// EF Core store of tournament draws and match results (D2), with the behavior of the former SQL functions
/// <c>save_tournament_draw_draft</c>, <c>set_tournament_draw_status</c>, <c>delete_tournament_draw_draft</c> and
/// <c>upsert_tournament_draw_match_result</c>. Every write reads the draw, checks the expected revision and the state
/// rules in C#, and stores its change with one <see cref="DbContext.SaveChangesAsync(CancellationToken)"/> (one
/// transaction) at the next revision.
/// </summary>
/// <remarks>
/// <para>Concurrency (D12) without row locks: <c>tournament_draws.revision</c> is an EF concurrency token, so the
/// update or delete of a draw only applies while the stored revision is still the one read. A writer that changed the
/// draw after this read (including a result write, which also bumps the revision) makes the change fail with
/// <see cref="TournamentDrawWriteConflict.ConcurrentModification"/> and nothing is stored. A draw or result created by
/// another writer after this read meets its unique key (<c>ux_tournament_draws_tournament</c>,
/// <c>pk_tournament_draw_match_results</c>), and a result of a draw deleted meanwhile its foreign key; these failures,
/// classified through <see cref="IDatabaseErrorClassifier"/>, have the same outcome.</para>
/// <para>The <c>results exist</c> rule only counts results whose status is not scheduled and whose match is in the
/// stored structure, so a result of a match the structure no longer has (orphan) never blocks a draft.</para>
/// <para>The match schedule (<c>tournament_match_schedules</c>) follows the draw in the same save: a saved draft
/// deletes the entries of matches its structure does not have or that are byes, and a deleted draft deletes them all.
/// Results never change the schedule.</para>
/// <para>Enum columns use <see cref="DrawWireNames"/>, JSON documents <see cref="TournamentDrawJson"/>, and every
/// timestamp is written as UTC truncated to microseconds, the precision the stored value keeps. Stored values outside
/// the contract throw <see cref="JsonException"/>; other store failures keep their <see cref="DbUpdateException"/>.
/// Entities a write tracks are detached when it ends, so the request's shared context keeps no stale draw.</para>
/// </remarks>
internal sealed class TournamentDrawRepository(
    ZonarHubDbContext context,
    IDatabaseErrorClassifier errors,
    IClock clock) : ITournamentDrawRepository
{
    /// <summary>
    /// Failures a concurrent writer of the same draw causes: a draw of the tournament or a result of the match stored
    /// after this read, or the draw deleted after this read (the result insert runs before the draw update).
    /// </summary>
    private static readonly HashSet<DatabaseError> ConcurrentWriteErrors =
    [
        new(DatabaseErrorKind.UniqueViolation, "ux_tournament_draws_tournament"),
        new(DatabaseErrorKind.UniqueViolation, "pk_tournament_draw_match_results"),
        new(DatabaseErrorKind.ForeignKeyViolation, "fk_tournament_draw_match_results_draw"),
    ];

    private static readonly string Scheduled = MatchStatus.Scheduled.ToWireName();
    private static readonly string Draft = TournamentDrawStatus.Draft.ToWireName();
    private static readonly string Published = TournamentDrawStatus.Published.ToWireName();

    public async Task<TournamentDrawSnapshot?> GetByTournamentIdAsync(
        Guid tournamentId,
        CancellationToken cancellationToken = default)
    {
        var row = await context.TournamentDraws.AsNoTracking()
            .FirstOrDefaultAsync(draw => draw.TournamentId == tournamentId, cancellationToken);
        if (row is null)
            return null;

        var results = await context.TournamentDrawMatchResults.AsNoTracking()
            .Where(result => result.DrawId == row.Id)
            .OrderBy(result => result.MatchId)
            .ToListAsync(cancellationToken);

        return new TournamentDrawSnapshot(ToRecord(row), results.Select(ToResult).ToList());
    }

    public async Task<TournamentDrawRecord> SaveDraftAsync(
        TournamentDrawDraft draft,
        TournamentDrawVersion? expected,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(draft);

        var structure = draft.Structure;
        var format = structure.Format.ToWireName();
        var participationFormat = structure.ParticipationFormat.ToWireName();
        var randomizationMode = structure.RandomizationMode.ToWireName();
        var options = TournamentDrawJson.WriteOptions(draft.Request.Options, draft.Scoring);
        var request = TournamentDrawJson.WriteRequest(draft.Request, draft.Scoring);
        var document = TournamentDrawJson.WriteDraw(structure);
        var now = Utc(clock.UtcNow);

        var stored = await context.TournamentDraws
            .FirstOrDefaultAsync(draw => draw.TournamentId == draft.TournamentId, cancellationToken);
        if (stored is null && expected is not null)
            throw Refused(TournamentDrawWriteConflict.ConcurrentModification);

        if (stored is not null)
        {
            if (expected is null || stored.Id != expected.DrawId || stored.Revision != expected.Revision)
                throw Refused(TournamentDrawWriteConflict.ConcurrentModification, stored);

            if (await HasResultsAsync(stored, cancellationToken))
                throw Refused(TournamentDrawWriteConflict.ResultsExist, stored);
        }

        // A new draw is fully set before it is tracked: the JSON comparer cannot snapshot an empty document.
        var row = stored ?? new TournamentDrawRow { Id = Guid.NewGuid(), TournamentId = draft.TournamentId, CreatedAtUtc = now };
        row.Revision = stored is null ? 0 : stored.Revision + 1;
        row.OrganizationId = draft.OrganizationId;
        row.Status = Draft;
        row.Format = format;
        row.ParticipationFormat = participationFormat;
        row.RandomizationMode = randomizationMode;
        row.Seed = structure.Seed.ToString(CultureInfo.InvariantCulture);
        row.Options = options;
        row.Request = request;
        row.Structure = document;
        row.PublishedAtUtc = null;
        row.UpdatedAtUtc = now;
        if (stored is null)
            context.TournamentDraws.Add(row);

        var stale = await StaleScheduleEntriesAsync(draft.TournamentId, PlayableMatchIds(structure), cancellationToken);
        context.TournamentMatchSchedules.RemoveRange(stale);

        await SaveAsync(cancellationToken, [row, .. stale]);
        return ToRecord(row);
    }

    public async Task<TournamentDrawRecord> SetStatusAsync(
        TournamentDrawVersion expected,
        TournamentDrawStatus status,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(expected);

        var wireStatus = status.ToWireName();
        var now = Utc(clock.UtcNow);
        var row = await FindExpectedAsync(expected, cancellationToken);

        row.Status = wireStatus;
        row.PublishedAtUtc = status == TournamentDrawStatus.Published ? row.PublishedAtUtc ?? now : null;
        row.UpdatedAtUtc = now;
        row.Revision++;

        await SaveAsync(cancellationToken, row);
        return ToRecord(row);
    }

    public async Task DeleteDraftAsync(TournamentDrawVersion expected, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(expected);

        var row = await FindExpectedAsync(expected, cancellationToken);
        if (await HasResultsAsync(row, cancellationToken))
            throw Refused(TournamentDrawWriteConflict.ResultsExist, row);

        if (row.Status != Draft)
            throw Refused(TournamentDrawWriteConflict.NotDraft, row);

        // The results go with the draw (ON DELETE CASCADE); the revision token guards the delete. The schedule belongs to
        // the tournament, so its entries are removed in the same save.
        var schedule = await StaleScheduleEntriesAsync(row.TournamentId, new HashSet<string>(), cancellationToken);
        context.TournamentDraws.Remove(row);
        context.TournamentMatchSchedules.RemoveRange(schedule);
        await SaveAsync(cancellationToken, [row, .. schedule]);
    }

    public async Task<RecordedTournamentDrawResult> UpsertResultAsync(
        TournamentDrawVersion expected,
        MatchResult result,
        Guid? courtId,
        MatchResultOrigin? origin = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(expected);
        ArgumentNullException.ThrowIfNull(result);

        var status = result.Status.ToWireName();
        var winnerSide = result.WinnerSide?.ToWireName();
        var sets = TournamentDrawJson.WriteSets(result.Sets);
        var now = Utc(clock.UtcNow);

        var draw = await FindExpectedAsync(expected, cancellationToken);
        var row = await context.TournamentDrawMatchResults.FirstOrDefaultAsync(
            stored => stored.DrawId == draw.Id && stored.MatchId == result.MatchId,
            cancellationToken);
        var isNew = row is null;
        row ??= new TournamentDrawMatchResultRow { DrawId = draw.Id, MatchId = result.MatchId, CreatedAtUtc = now };
        row.Status = status;
        row.Sets = sets;
        row.WinnerSide = winnerSide;
        row.HomeGoals = result.Goals?.Home;
        row.AwayGoals = result.Goals?.Away;
        row.HomePenalties = result.Penalties?.Home;
        row.AwayPenalties = result.Penalties?.Away;
        row.CourtId = courtId;
        row.CourtName = result.CourtName;
        row.ScheduledAtUtc = Utc(result.ScheduledAtUtc);
        row.StartedAtUtc = Utc(result.StartedAtUtc);
        row.FinishedAtUtc = Utc(result.FinishedAtUtc);
        row.UpdatedAtUtc = now;
        row.OriginChannel = origin?.Channel;
        row.OriginUserId = origin?.UserId;
        row.OriginApiKeyId = origin?.ApiKeyId;
        row.OriginReference = origin?.Reference;
        row.OriginReportedBy = origin?.ReportedBy;
        if (isNew)
            context.TournamentDrawMatchResults.Add(row);

        // Only the revision of the draw changes, as the SQL function did; its update time is the draw's own.
        draw.Revision++;

        await SaveAsync(cancellationToken, draw, row);
        return new RecordedTournamentDrawResult(ToResult(row), draw.Revision);
    }

    public async Task<PublishedTournamentDraw?> GetPublishedByTournamentIdAsync(
        Guid tournamentId,
        CancellationToken cancellationToken = default)
    {
        // Never reads the submitted request, the owner ids, the court ids or the result origins.
        var draw = await context.TournamentDraws.AsNoTracking()
            .Where(row => row.TournamentId == tournamentId && row.Status == Published)
            .Select(row => new
            {
                row.Id,
                row.TournamentId,
                row.Options,
                row.Structure,
                row.PublishedAtUtc,
                row.UpdatedAtUtc,
            })
            .FirstOrDefaultAsync(cancellationToken);
        if (draw is null)
            return null;

        var results = await context.TournamentDrawMatchResults.AsNoTracking()
            .Where(result => result.DrawId == draw.Id)
            .OrderBy(result => result.MatchId)
            .Select(result => new TournamentDrawMatchResultRow
            {
                MatchId = result.MatchId,
                Status = result.Status,
                Sets = result.Sets,
                WinnerSide = result.WinnerSide,
                HomeGoals = result.HomeGoals,
                AwayGoals = result.AwayGoals,
                HomePenalties = result.HomePenalties,
                AwayPenalties = result.AwayPenalties,
                CourtName = result.CourtName,
                ScheduledAtUtc = result.ScheduledAtUtc,
                StartedAtUtc = result.StartedAtUtc,
                FinishedAtUtc = result.FinishedAtUtc,
                UpdatedAtUtc = result.UpdatedAtUtc,
            })
            .ToListAsync(cancellationToken);

        var (options, scoring) = TournamentDrawJson.ReadOptions(draw.Options);
        return new PublishedTournamentDraw(
            draw.TournamentId,
            TournamentDrawJson.ReadDraw(draw.Structure),
            options,
            scoring,
            AsUtc(draw.PublishedAtUtc!.Value),
            AsUtc(draw.UpdatedAtUtc),
            results.Select(ToResult).ToList());
    }

    /// <summary>The tracked schedule entries of the tournament whose match is not in <paramref name="playable"/>.</summary>
    private async Task<List<TournamentMatchScheduleRow>> StaleScheduleEntriesAsync(
        Guid tournamentId,
        IReadOnlySet<string> playable,
        CancellationToken cancellationToken)
    {
        var entries = await context.TournamentMatchSchedules
            .Where(entry => entry.TournamentId == tournamentId)
            .ToListAsync(cancellationToken);
        var stale = entries.Where(entry => !playable.Contains(entry.MatchId)).ToList();
        Detach([.. entries.Except(stale)]);
        return stale;
    }

    /// <summary>Ids of the structure's matches that are played (byes excluded).</summary>
    private static IReadOnlySet<string> PlayableMatchIds(ZonarHub.Domain.Draws.Draw structure) =>
        structure.Phases
            .SelectMany(phase => phase.Matches)
            .Where(match => !match.IsBye)
            .Select(match => match.Id)
            .ToHashSet(StringComparer.Ordinal);

    /// <summary>The tracked draw at <paramref name="expected"/>; a missing draw or another revision is refused.</summary>
    private async Task<TournamentDrawRow> FindExpectedAsync(
        TournamentDrawVersion expected,
        CancellationToken cancellationToken)
    {
        var row = await context.TournamentDraws.FirstOrDefaultAsync(draw => draw.Id == expected.DrawId, cancellationToken);
        if (row is null)
            throw Refused(TournamentDrawWriteConflict.ConcurrentModification);

        return row.Revision == expected.Revision
            ? row
            : throw Refused(TournamentDrawWriteConflict.ConcurrentModification, row);
    }

    /// <summary>
    /// Whether a match of the draw's stored structure (any phase round or group round) has a result other than
    /// scheduled; results of matches the structure no longer has are ignored.
    /// </summary>
    private async Task<bool> HasResultsAsync(TournamentDrawRow draw, CancellationToken cancellationToken)
    {
        var decided = await context.TournamentDrawMatchResults.AsNoTracking()
            .Where(result => result.DrawId == draw.Id && result.Status != Scheduled)
            .Select(result => result.MatchId)
            .ToListAsync(cancellationToken);
        if (decided.Count == 0)
            return false;

        var structure = TournamentDrawJson.ReadDraw(draw.Structure);
        return structure.Phases
            .SelectMany(phase => phase.Rounds.Concat(phase.Groups.SelectMany(group => group.Rounds)))
            .SelectMany(round => round.Matches)
            .Any(match => decided.Contains(match.Id, StringComparer.Ordinal));
    }

    /// <summary>
    /// Stores the tracked change in one transaction. A change another writer made first (the revision token or one of
    /// <see cref="ConcurrentWriteErrors"/>) is refused as a concurrent modification; the entities are always detached
    /// afterwards.
    /// </summary>
    private async Task SaveAsync(CancellationToken cancellationToken, params object[] entities)
    {
        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new TournamentDrawConcurrencyException(TournamentDrawWriteConflict.ConcurrentModification);
        }
        catch (DbUpdateException error) when (ConcurrentWriteErrors.Contains(errors.Classify(error)))
        {
            throw new TournamentDrawConcurrencyException(TournamentDrawWriteConflict.ConcurrentModification);
        }
        finally
        {
            Detach(entities);
        }
    }

    private TournamentDrawConcurrencyException Refused(TournamentDrawWriteConflict conflict, params object[] tracked)
    {
        Detach(tracked);
        return new TournamentDrawConcurrencyException(conflict);
    }

    private void Detach(object[] entities)
    {
        foreach (var entity in entities)
            context.Entry(entity).State = EntityState.Detached;
    }

    private static TournamentDrawRecord ToRecord(TournamentDrawRow row)
    {
        var (options, scoring) = TournamentDrawJson.ReadOptions(row.Options);
        return new TournamentDrawRecord(
            row.Id,
            row.TournamentId,
            row.OrganizationId,
            Parse<TournamentDrawStatus>(row.Status, "status", DrawWireNames.TryParse),
            TournamentDrawJson.ReadDraw(row.Structure),
            TournamentDrawJson.ReadRequest(row.Request).Request,
            options,
            scoring,
            row.PublishedAtUtc is { } publishedAt ? AsUtc(publishedAt) : null,
            AsUtc(row.CreatedAtUtc),
            AsUtc(row.UpdatedAtUtc),
            row.Revision);
    }

    private static TournamentDrawMatchResult ToResult(TournamentDrawMatchResultRow row) => new(
        new MatchResult(
            row.MatchId,
            Parse<MatchStatus>(row.Status, "status", DrawWireNames.TryParse),
            TournamentDrawJson.ReadSets(row.Sets),
            row.WinnerSide is null ? null : Parse<MatchSide>(row.WinnerSide, "winner_side", DrawWireNames.TryParse),
            row.CourtName,
            row.ScheduledAtUtc is { } scheduled ? AsUtc(scheduled) : null,
            row.StartedAtUtc is { } started ? AsUtc(started) : null,
            row.FinishedAtUtc is { } finished ? AsUtc(finished) : null)
        {
            Goals = Score(row.HomeGoals, row.AwayGoals),
            Penalties = Score(row.HomePenalties, row.AwayPenalties),
        },
        row.CourtId,
        AsUtc(row.UpdatedAtUtc),
        row.OriginChannel is { } channel
            ? new MatchResultOrigin(channel, row.OriginUserId, row.OriginApiKeyId, row.OriginReference, row.OriginReportedBy)
            : null);

    /// <summary>The score of two stored columns; null when either is null.</summary>
    private static GoalScore? Score(int? home, int? away) =>
        home is { } h && away is { } a ? new GoalScore(h, a) : null;

    private delegate bool Parser<T>(string? name, out T value);

    private static T Parse<T>(string value, string column, Parser<T> parse) =>
        parse(value, out var parsed) ? parsed : throw new JsonException($"Unknown stored {column} '{value}'.");

    /// <summary>
    /// A time to store: local times are converted, unspecified times are already UTC by the <see cref="MatchResult"/>
    /// and <see cref="IClock"/> contracts, and sub-microsecond ticks are dropped so the returned value is the stored one.
    /// </summary>
    private static DateTime Utc(DateTime value)
    {
        var utc = value.Kind == DateTimeKind.Local
            ? value.ToUniversalTime()
            : DateTime.SpecifyKind(value, DateTimeKind.Utc);
        return utc.AddTicks(-(utc.Ticks % TimeSpan.TicksPerMicrosecond));
    }

    private static DateTime? Utc(DateTime? value) => value is { } time ? Utc(time) : null;

    /// <summary>A stored time is UTC whatever kind the provider reads it with.</summary>
    private static DateTime AsUtc(DateTime value) => DateTime.SpecifyKind(value, DateTimeKind.Utc);
}
