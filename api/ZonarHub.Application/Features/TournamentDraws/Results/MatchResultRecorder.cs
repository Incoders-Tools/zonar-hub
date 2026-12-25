using ZonarHub.Application.Abstractions;
using ZonarHub.Application.Features.TournamentDraws.Courts;
using ZonarHub.Domain.Common;
using ZonarHub.Domain.Draws.Results;

namespace ZonarHub.Application.Features.TournamentDraws.Results;

/// <summary>A result written by <see cref="MatchResultRecorder"/>: the draw it was written to and its stored results.</summary>
/// <param name="Draw">The draw record as read before the write (its revision is the one the write expected).</param>
/// <param name="Results">Every stored result of the draw after the write.</param>
internal sealed record RecordedMatchResult(TournamentDrawRecord Draw, IReadOnlyList<TournamentDrawMatchResult> Results);

/// <summary>
/// The single path that records a match result of a tournament the caller may write (D3, D4, T2), shared by the admin
/// draw endpoint and the integration API: the caller has already applied its own access rule to the tournament.
/// </summary>
/// <remarks>
/// A completed goals result sent without a winner takes it from its goals or penalties
/// (<see cref="GoalScoring.WithDerivedWinner"/>). The result is checked with <see cref="DrawProgression.CanRecordResult"/>
/// against the draw resolved with its stored results, so every <see cref="MatchResultErrors"/> code reaches the client
/// unchanged. Clearing is a
/// <see cref="MatchStatus.Scheduled"/> result without sets or winner: it is subject to the same lock rule as clearing
/// with <c>null</c> and keeps the court and schedule, since the store has no single-result delete. The result is written
/// at the revision the check was made on (D12): when the draw changed meanwhile (for example another result that would
/// lock this match), nothing is written and the request fails with <see cref="TournamentDrawErrors.ConcurrentModification"/>.
/// A <see cref="MatchResultBody.CourtId"/> must be one of the tournament's <see cref="TournamentDrawCourts"/>, otherwise
/// nothing is written and the request fails with <see cref="TournamentDrawErrors.InvalidCourt"/>; the court's current
/// name replaces any <see cref="MatchResultBody.CourtName"/> sent with it (D13). A court id equal to the one already
/// stored for the match is kept with its stored name without re-validation, so a court later deactivated or removed from
/// the tournament does not block editing the result. Without a court id the free-text name is stored as sent. The
/// result is stored with its <see cref="MatchResultOrigin"/>.
/// </remarks>
internal sealed class MatchResultRecorder(ITournamentDrawRepository draws, ICourtRepository courts, IComplexRepository complexes)
{
    private readonly TournamentDrawCourts _courts = new(courts, complexes);

    public async Task<Result<RecordedMatchResult>> RecordAsync(
        TournamentAdminDto tournament,
        string matchId,
        MatchResultBody body,
        MatchResultOrigin origin,
        CancellationToken cancellationToken)
    {
        var snapshot = await draws.GetByTournamentIdAsync(tournament.Id, cancellationToken);
        if (snapshot is null)
            return Result.Failure<RecordedMatchResult>(TournamentDrawErrors.NotFound);

        var mapped = TournamentDrawRequestMapper.ToMatchResult(matchId, body);
        if (mapped.IsFailure)
            return Result.Failure<RecordedMatchResult>(mapped.Error);

        var result = mapped.Value;
        var stored = snapshot.Results.FirstOrDefault(
            existing => string.Equals(existing.Result.MatchId, matchId, StringComparison.Ordinal));
        if (body.CourtId is { } courtId && stored?.CourtId == courtId)
        {
            result = result with { CourtName = stored.Result.CourtName };
        }
        else if (body.CourtId is { } otherCourtId)
        {
            var court = await _courts.FindAsync(tournament, otherCourtId, cancellationToken);
            if (court is null)
                return Result.Failure<RecordedMatchResult>(TournamentDrawErrors.InvalidCourt);

            result = result with { CourtName = court.Name };
        }

        var record = snapshot.Draw;
        result = GoalScoring.WithDerivedWinner(result, record.Scoring);
        var current = TournamentDrawScope.CurrentResults(record.Structure, snapshot.Results);
        var resolved = TournamentDrawScope.Resolve(record.Structure, current, record.Scoring);
        var allowed = DrawProgression.CanRecordResult(resolved, matchId, result);
        if (allowed.IsFailure)
            return Result.Failure<RecordedMatchResult>(allowed.Error);

        var written = await TournamentDrawScope.WriteAsync(
            () => draws.UpsertResultAsync(record.Version, result, body.CourtId, origin, cancellationToken));
        if (written.IsFailure)
            return Result.Failure<RecordedMatchResult>(written.Error);

        var updated = snapshot.Results
            .Where(existing => !string.Equals(existing.Result.MatchId, matchId, StringComparison.Ordinal))
            .Append(written.Value.Result)
            .ToList();
        return Result.Success(new RecordedMatchResult(record, updated));
    }
}
