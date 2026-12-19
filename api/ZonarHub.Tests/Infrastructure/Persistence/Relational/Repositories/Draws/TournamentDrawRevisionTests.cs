using ZonarHub.Application.Abstractions;
using ZonarHub.Domain.Draws;
using ZonarHub.Domain.Draws.Results;
using static ZonarHub.Tests.Domain.Draws.DrawTestData;
using static ZonarHub.Tests.Infrastructure.Persistence.Relational.Repositories.Draws.DrawStore;

namespace ZonarHub.Tests.Infrastructure.Persistence.Relational.Repositories.Draws;

/// <summary>
/// Revision rules of tournament draw writes (D12), ported from the former SQL test <c>tournament_draw_revisions.sql</c>:
/// every write checks the expected revision and bumps it, refused writes store nothing, results other than scheduled
/// block replacing and deleting a draft unless their match is no longer in the structure (orphans), and concurrent
/// writers of the same draw are refused through the revision token and the unique keys instead of row locks.
/// </summary>
[Collection(PostgreSqlCollection.Name)]
public sealed class TournamentDrawRevisionTests(PostgreSqlFixture fixture) : IAsyncLifetime
{
    private DrawStore _store = null!;

    public async Task InitializeAsync() => _store = await CreateAsync(fixture, GetType());

    public async Task DisposeAsync() => await _store.DisposeAsync();

    [Fact]
    public async Task Lifecycle_ChecksAndBumpsTheRevisionOnEveryWrite()
    {
        var (t, o) = await _store.AddTournamentAsync();

        // Insert: no draw expected, revision 0.
        var saved = await _store.Repository().SaveDraftAsync(Draft(t, o, Knockout4(seed: 7)), null);
        var draw = saved.Id;
        Assert.Equal((0, TournamentDrawStatus.Draft, 7UL, t), (saved.Revision, saved.Status, saved.Structure.Seed, saved.TournamentId));

        // A second insert (the draw was created meanwhile), a wrong revision and a wrong draw id are concurrent changes.
        await AssertRefused(TournamentDrawWriteConflict.ConcurrentModification, () => Save(t, o, null, seed: 8));
        await AssertRefused(TournamentDrawWriteConflict.ConcurrentModification, () => Save(t, o, new(draw, 5), seed: 8));
        await AssertRefused(TournamentDrawWriteConflict.ConcurrentModification, () => Save(t, o, new(Guid.NewGuid(), 0), seed: 8));
        await AssertDraw(t, seed: "7", revision: 0);

        // Replace at the current revision: same id, next revision.
        saved = await Save(t, o, new(draw, 0), seed: 8);
        Assert.Equal((draw, 1, 8UL), (saved.Id, saved.Revision, saved.Structure.Seed));

        // Result upsert: check, upsert and bump in one call; a stale revision writes nothing.
        var written = await _store.Repository().UpsertResultAsync(new(draw, 1), ScheduledAt("KO-R1-M1", "Court 2"), null);
        Assert.Equal((2, "Court 2"), (written.Revision, written.Result.Result.CourtName));
        Assert.Empty(written.Result.Result.Sets);
        await AssertRefused(
            TournamentDrawWriteConflict.ConcurrentModification,
            () => _store.Repository().UpsertResultAsync(new(draw, 1), InProgress("KO-R1-M2"), null));
        Assert.Single(await _store.ResultRowsAsync(draw));
        await AssertDraw(t, seed: "8", revision: 2);
        written = await _store.Repository().UpsertResultAsync(new(draw, 2), Decided("KO-R1-M1"), null);
        Assert.Equal((3, "completed"), (written.Revision, Assert.Single(await _store.ResultRowsAsync(draw)).Status));

        // A started match blocks replacing and deleting, even at the current revision.
        await AssertRefused(TournamentDrawWriteConflict.ResultsExist, () => Save(t, o, new(draw, 3), seed: 9));
        await AssertRefused(TournamentDrawWriteConflict.ResultsExist, () => _store.Repository().DeleteDraftAsync(new(draw, 3)));

        // Publish: stale refused; publishing again keeps the first publication time.
        await AssertRefused(
            TournamentDrawWriteConflict.ConcurrentModification,
            () => _store.Repository().SetStatusAsync(new(draw, 2), TournamentDrawStatus.Published));
        _store.Clock.UtcNow = Now.AddMinutes(5);
        saved = await _store.Repository().SetStatusAsync(new(draw, 3), TournamentDrawStatus.Published);
        Assert.Equal((4, TournamentDrawStatus.Published, Now.AddMinutes(5)), (saved.Revision, saved.Status, saved.PublishedAtUtc));
        _store.Clock.UtcNow = Now.AddMinutes(6);
        saved = await _store.Repository().SetStatusAsync(new(draw, 4), TournamentDrawStatus.Published);
        Assert.Equal((5, Now.AddMinutes(5)), (saved.Revision, saved.PublishedAtUtc));

        // Clearing the result unblocks the delete only once the draw is a draft again.
        written = await _store.Repository().UpsertResultAsync(new(draw, 5), new("KO-R1-M1", MatchStatus.Scheduled), null);
        Assert.Equal(6, written.Revision);
        await AssertRefused(TournamentDrawWriteConflict.NotDraft, () => _store.Repository().DeleteDraftAsync(new(draw, 6)));
        saved = await _store.Repository().SetStatusAsync(new(draw, 6), TournamentDrawStatus.Draft);
        Assert.Equal((7, TournamentDrawStatus.Draft, (DateTime?)null), (saved.Revision, saved.Status, saved.PublishedAtUtc));

        // Delete: stale refused, then the draw goes with its results.
        await AssertRefused(TournamentDrawWriteConflict.ConcurrentModification, () => _store.Repository().DeleteDraftAsync(new(draw, 6)));
        await _store.Repository().DeleteDraftAsync(new(draw, 7));
        Assert.Null(await _store.DrawRowAsync(t));
        Assert.Empty(await _store.ResultRowsAsync(draw));

        // Every write of a deleted draw is a concurrent change, and a save expecting it does not recreate it.
        await AssertRefused(
            TournamentDrawWriteConflict.ConcurrentModification,
            () => _store.Repository().SetStatusAsync(new(draw, 7), TournamentDrawStatus.Published));
        await AssertRefused(
            TournamentDrawWriteConflict.ConcurrentModification,
            () => _store.Repository().UpsertResultAsync(new(draw, 7), ScheduledAt("KO-R1-M1"), null));
        await AssertRefused(TournamentDrawWriteConflict.ConcurrentModification, () => _store.Repository().DeleteDraftAsync(new(draw, 7)));
        await AssertRefused(TournamentDrawWriteConflict.ConcurrentModification, () => Save(t, o, new(draw, 7), seed: 9));
        Assert.Null(await _store.DrawRowAsync(t));
    }

    [Fact]
    public async Task OrphanResults_DoNotBlock_WhileResultsOfGroupAndKnockoutMatchesDo()
    {
        var (t, o) = await _store.AddTournamentAsync();
        var structure = GroupsThenKnockout();
        var groupMatch = GroupStage(structure).Groups[0].Rounds[0].Matches[0].Id;
        var knockoutMatch = Knockout(structure).Rounds[0].Matches[0].Id;
        Assert.DoesNotContain(GroupStage(structure).Groups[0].Rounds[0].Matches, match => match.Id == knockoutMatch);
        var draw = (await _store.Repository().SaveDraftAsync(Draft(t, o, structure), null)).Id;

        // A decided result of a match the structure no longer has (orphan) does not block replacing the draft.
        var written = await _store.Repository().UpsertResultAsync(new(draw, 0), Decided("OLD-R1-M1"), null);
        Assert.Equal(1, written.Revision);
        var saved = await _store.Repository().SaveDraftAsync(Draft(t, o, structure), new(draw, 1));
        Assert.Equal(2, saved.Revision);
        Assert.Contains(await _store.ResultRowsAsync(draw), result => result.MatchId == "OLD-R1-M1");

        // A started match of the structure still blocks, in a group round and in a knockout round.
        Assert.Equal(3, (await _store.Repository().UpsertResultAsync(new(draw, 2), InProgress(groupMatch), null)).Revision);
        await AssertRefused(TournamentDrawWriteConflict.ResultsExist, () => _store.Repository().SaveDraftAsync(Draft(t, o, structure), new(draw, 3)));
        await AssertRefused(TournamentDrawWriteConflict.ResultsExist, () => _store.Repository().DeleteDraftAsync(new(draw, 3)));
        await _store.Repository().UpsertResultAsync(new(draw, 3), ScheduledAt(groupMatch), null);
        await _store.Repository().UpsertResultAsync(new(draw, 4), Decided(knockoutMatch), null);
        await AssertRefused(TournamentDrawWriteConflict.ResultsExist, () => _store.Repository().SaveDraftAsync(Draft(t, o, structure), new(draw, 5)));
        await AssertRefused(TournamentDrawWriteConflict.ResultsExist, () => _store.Repository().DeleteDraftAsync(new(draw, 5)));
        Assert.Equal(5, (await _store.DrawRowAsync(t))!.Revision);

        // Once only the orphan is decided, the draft can be deleted and takes the orphan with it.
        await _store.Repository().UpsertResultAsync(new(draw, 5), ScheduledAt(knockoutMatch), null);
        await _store.Repository().DeleteDraftAsync(new(draw, 6));
        Assert.Null(await _store.DrawRowAsync(t));
        Assert.Empty(await _store.ResultRowsAsync(draw));
    }

    [Fact]
    public async Task InsertRace_ADrawCreatedAfterTheLookup_MeetsTheUniqueIndex_AndIsAConcurrentChange()
    {
        var (t, o) = await _store.AddTournamentAsync();
        var other = _store.Repository();
        var repository = _store.Repository(
            interceptors: new BeforeSaveInterceptor(() => other.SaveDraftAsync(Draft(t, o, Knockout4(seed: 1)), null)));

        await AssertRefused(TournamentDrawWriteConflict.ConcurrentModification, () => repository.SaveDraftAsync(Draft(t, o, Knockout4(seed: 2)), null));

        await AssertDraw(t, seed: "1", revision: 0);
    }

    [Fact]
    public async Task ReplaceRace_AResultRecordedAfterTheChecks_FailsTheRevisionToken_AndTheDraftIsKept()
    {
        var (t, o) = await _store.AddTournamentAsync();
        var draw = (await _store.Repository().SaveDraftAsync(Draft(t, o, Knockout4(seed: 1)), null)).Id;
        var other = _store.Repository();
        var repository = _store.Repository(
            interceptors: new BeforeSaveInterceptor(() => other.UpsertResultAsync(new(draw, 0), Decided("KO-R1-M1"), null)));

        await AssertRefused(
            TournamentDrawWriteConflict.ConcurrentModification,
            () => repository.SaveDraftAsync(Draft(t, o, Knockout4(seed: 2)), new(draw, 0)));

        await AssertDraw(t, seed: "1", revision: 1);
        Assert.Equal("completed", Assert.Single(await _store.ResultRowsAsync(draw)).Status);
    }

    [Fact]
    public async Task StatusRace_AnotherWriteAfterTheRead_FailsTheRevisionToken()
    {
        var (t, o) = await _store.AddTournamentAsync();
        var draw = (await _store.Repository().SaveDraftAsync(Draft(t, o, Knockout4(seed: 1)), null)).Id;
        var other = _store.Repository();
        var repository = _store.Repository(
            interceptors: new BeforeSaveInterceptor(() => other.SetStatusAsync(new(draw, 0), TournamentDrawStatus.Published)));

        await AssertRefused(
            TournamentDrawWriteConflict.ConcurrentModification,
            () => repository.SetStatusAsync(new(draw, 0), TournamentDrawStatus.Draft));

        Assert.Equal(("published", 1), ((await _store.DrawRowAsync(t))!.Status, (await _store.DrawRowAsync(t))!.Revision));
    }

    [Fact]
    public async Task DeleteRace_AnotherWriteAfterTheChecks_FailsTheRevisionToken_AndTheDrawStays()
    {
        var (t, o) = await _store.AddTournamentAsync();
        var draw = (await _store.Repository().SaveDraftAsync(Draft(t, o, Knockout4(seed: 1)), null)).Id;
        var other = _store.Repository();
        var repository = _store.Repository(
            interceptors: new BeforeSaveInterceptor(() => other.UpsertResultAsync(new(draw, 0), Decided("KO-R1-M1"), null)));

        await AssertRefused(TournamentDrawWriteConflict.ConcurrentModification, () => repository.DeleteDraftAsync(new(draw, 0)));

        await AssertDraw(t, seed: "1", revision: 1);
    }

    [Fact]
    public async Task ResultRace_TheSameMatchRecordedAfterTheRead_IsAConcurrentChange_AndTheFirstResultStays()
    {
        var (t, o) = await _store.AddTournamentAsync();
        var draw = (await _store.Repository().SaveDraftAsync(Draft(t, o, Knockout4(seed: 1)), null)).Id;
        var other = _store.Repository();
        var repository = _store.Repository(
            interceptors: new BeforeSaveInterceptor(() => other.UpsertResultAsync(new(draw, 0), Decided("KO-R1-M1"), null)));

        await AssertRefused(
            TournamentDrawWriteConflict.ConcurrentModification,
            () => repository.UpsertResultAsync(new(draw, 0), InProgress("KO-R1-M1"), null));

        await AssertDraw(t, seed: "1", revision: 1);
        Assert.Equal("completed", Assert.Single(await _store.ResultRowsAsync(draw)).Status);
    }

    [Fact]
    public async Task ResultRace_TheDrawDeletedAfterTheRead_IsAConcurrentChange_AndNothingIsStored()
    {
        var (t, o) = await _store.AddTournamentAsync();
        var draw = (await _store.Repository().SaveDraftAsync(Draft(t, o, Knockout4(seed: 1)), null)).Id;
        var other = _store.Repository();
        var repository = _store.Repository(
            interceptors: new BeforeSaveInterceptor(() => other.DeleteDraftAsync(new(draw, 0))));

        await AssertRefused(
            TournamentDrawWriteConflict.ConcurrentModification,
            () => repository.UpsertResultAsync(new(draw, 0), ScheduledAt("KO-R1-M1"), null));

        Assert.Null(await _store.DrawRowAsync(t));
        Assert.Empty(await _store.ResultRowsAsync(draw));
    }

    [Fact]
    public async Task ParallelWriters_OfOneRevision_ExactlyOneWins()
    {
        var (t, o) = await _store.AddTournamentAsync();
        var draw = (await _store.Repository().SaveDraftAsync(Draft(t, o, Knockout4(seed: 1)), null)).Id;
        var writers = Enumerable.Range(1, 8)
            .Select(index => (Repository: _store.Repository(), MatchId: index % 2 == 0 ? "KO-R1-M1" : "KO-R1-M2"))
            .ToList();

        var outcomes = await Task.WhenAll(writers.Select(async writer =>
        {
            try
            {
                await writer.Repository.UpsertResultAsync(new(draw, 0), ScheduledAt(writer.MatchId, writer.MatchId), null);
                return (TournamentDrawWriteConflict?)null;
            }
            catch (TournamentDrawConcurrencyException error)
            {
                return error.Conflict;
            }
        }));

        Assert.Single(outcomes, outcome => outcome is null);
        Assert.All(outcomes.Where(outcome => outcome is not null), outcome => Assert.Equal(TournamentDrawWriteConflict.ConcurrentModification, outcome));
        await AssertDraw(t, seed: "1", revision: 1);
        Assert.Single(await _store.ResultRowsAsync(draw));
    }

    private Task<TournamentDrawRecord> Save(Guid tournamentId, Guid organizationId, TournamentDrawVersion? expected, ulong seed) =>
        _store.Repository().SaveDraftAsync(Draft(tournamentId, organizationId, Knockout4(seed)), expected);

    private async Task AssertDraw(Guid tournamentId, string seed, int revision)
    {
        var row = (await _store.DrawRowAsync(tournamentId))!;
        Assert.Equal((seed, revision), (row.Seed, row.Revision));
    }

    private static async Task AssertRefused(TournamentDrawWriteConflict expected, Func<Task> write)
    {
        var error = await Assert.ThrowsAsync<TournamentDrawConcurrencyException>(write);
        Assert.Equal(expected, error.Conflict);
    }
}
