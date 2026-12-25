using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ZonarHub.Application.Abstractions;
using ZonarHub.Domain.Draws;
using ZonarHub.Domain.Draws.Results;
using ZonarHub.Infrastructure.Persistence;
using ZonarHub.Infrastructure.Persistence.Relational;
using ZonarHub.Infrastructure.Persistence.Relational.Repositories.Draws;
using ZonarHub.Infrastructure.Persistence.Relational.Rows;
using ZonarHub.Tests.Common;
using static ZonarHub.Tests.Domain.Draws.DrawTestData;
using static ZonarHub.Tests.Infrastructure.Persistence.Relational.Repositories.Draws.DrawStore;

namespace ZonarHub.Tests.Infrastructure.Persistence.Relational.Repositories.Draws;

/// <summary>
/// EF Core store of tournament draws (D2) on PostgreSQL: reads, the mapping of every column and document, UTC times,
/// stored values outside the contract and store failures. The revision rules are covered by
/// <see cref="TournamentDrawRevisionTests"/>.
/// </summary>
[Collection(PostgreSqlCollection.Name)]
public sealed class TournamentDrawRepositoryTests(PostgreSqlFixture fixture) : IAsyncLifetime
{
    private DrawStore _store = null!;

    public async Task InitializeAsync() => _store = await CreateAsync(fixture, GetType());

    public async Task DisposeAsync() => await _store.DisposeAsync();

    [Fact]
    public async Task GetByTournamentId_NoDraw_ReturnsNull()
    {
        var (tournamentId, _) = await _store.AddTournamentAsync();

        Assert.Null(await _store.Repository().GetByTournamentIdAsync(tournamentId));
        Assert.Null(await _store.Repository().GetPublishedByTournamentIdAsync(tournamentId));
    }

    [Fact]
    public async Task SaveDraft_Inserts_AndTheReadReturnsEveryValueAsSaved()
    {
        var (tournamentId, organizationId) = await _store.AddTournamentAsync();
        var structure = Generate(SingleElimination(
            Participants(4, i => i),
            RandomizationPolicy.Seeded(18_000_000_000_000_000_001),
            thirdPlaceMatch: true,
            participationFormat: ParticipationFormat.Pair));
        var draft = Draft(tournamentId, organizationId, structure);

        var saved = await _store.Repository().SaveDraftAsync(draft, expected: null);
        var snapshot = await _store.Repository().GetByTournamentIdAsync(tournamentId);

        Assert.Equal((tournamentId, organizationId, TournamentDrawStatus.Draft, 0), (saved.TournamentId, saved.OrganizationId, saved.Status, saved.Revision));
        Assert.NotEqual(Guid.Empty, saved.Id);
        Assert.Equal(new TournamentDrawVersion(saved.Id, 0), saved.Version);
        Assert.Null(saved.PublishedAtUtc);
        AssertUtc(Now, saved.CreatedAtUtc);
        AssertUtc(Now, saved.UpdatedAtUtc);
        Assert.Equal(Snapshot(structure), Snapshot(saved.Structure));
        Assert.Equal(structure.Seed, saved.Structure.Seed);
        Assert.Equal(new DrawOptions(Knockout: new KnockoutOptions(true)), saved.Options);
        Assert.Equal((3, false), (saved.Scoring.BestOf, saved.Scoring.ThirdSetSuperTiebreak));
        Assert.Null(saved.Request.Randomization.Seed);
        Assert.Equal(["p1", "p2", "p3", "p4"], saved.Request.Participants.Select(p => p.Id));

        var read = snapshot!.Draw;
        Assert.Equal(
            (saved.Id, saved.TournamentId, saved.OrganizationId, saved.Status, saved.Options, saved.Scoring, saved.PublishedAtUtc, saved.CreatedAtUtc, saved.UpdatedAtUtc, saved.Revision),
            (read.Id, read.TournamentId, read.OrganizationId, read.Status, read.Options, read.Scoring, read.PublishedAtUtc, read.CreatedAtUtc, read.UpdatedAtUtc, read.Revision));
        Assert.Equal(saved.Request.Participants.Select(p => p.Id), read.Request.Participants.Select(p => p.Id));
        Assert.Equal(Snapshot(structure), Snapshot(snapshot.Draw.Structure));
        Assert.Empty(snapshot.Results);
    }

    [Fact]
    public async Task SaveDraft_StoresTheColumnsAndTheVersionedDocumentsOfTheFormerSchema()
    {
        var (tournamentId, organizationId) = await _store.AddTournamentAsync();
        var structure = Knockout4(seed: ulong.MaxValue);
        var draft = Draft(tournamentId, organizationId, structure);

        await _store.Repository().SaveDraftAsync(draft, expected: null);

        var row = (await _store.DrawRowAsync(tournamentId))!;
        Assert.Equal(
            ("draft", "singleElimination", "pair", "seeded", "18446744073709551615"),
            (row.Status, row.Format, row.ParticipationFormat, row.RandomizationMode, row.Seed));
        Assert.Equal(TournamentDrawJson.WriteDraw(structure).GetRawText(), row.Structure.GetRawText());
        Assert.Equal(TournamentDrawJson.WriteRequest(draft.Request, draft.Scoring).GetRawText(), row.Request.GetRawText());
        Assert.Equal(TournamentDrawJson.WriteOptions(draft.Request.Options, draft.Scoring).GetRawText(), row.Options.GetRawText());
    }

    [Fact]
    public async Task SaveDraft_Replace_KeepsIdCreationTimeAndResults_AndClearsThePublication()
    {
        var (tournamentId, organizationId) = await _store.AddTournamentAsync();
        var created = await _store.Repository().SaveDraftAsync(Draft(tournamentId, organizationId, Knockout4()), null);
        var published = await _store.Repository().SetStatusAsync(created.Version, TournamentDrawStatus.Published);
        await _store.Repository().UpsertResultAsync(published.Version, ScheduledAt("KO-R1-M1", "Court 2"), null);
        var otherOrganization = TestRows.Organization();
        await _store.InsertAsync(otherOrganization);
        _store.Clock.UtcNow = Now.AddMinutes(5);

        var replaced = await _store.Repository().SaveDraftAsync(
            Draft(tournamentId, otherOrganization.Id, Knockout4(seed: 8)),
            new TournamentDrawVersion(created.Id, 2));

        Assert.Equal((created.Id, 3, TournamentDrawStatus.Draft), (replaced.Id, replaced.Revision, replaced.Status));
        Assert.Equal(otherOrganization.Id, replaced.OrganizationId);
        Assert.Equal(8UL, replaced.Structure.Seed);
        Assert.Null(replaced.PublishedAtUtc);
        AssertUtc(Now, replaced.CreatedAtUtc);
        AssertUtc(Now.AddMinutes(5), replaced.UpdatedAtUtc);
        Assert.Equal("8", (await _store.DrawRowAsync(tournamentId))!.Seed);
        Assert.Equal("KO-R1-M1", Assert.Single(await _store.ResultRowsAsync(created.Id)).MatchId);
    }

    [Theory]
    [InlineData(TournamentDrawStatus.Published)]
    [InlineData(TournamentDrawStatus.Draft)]
    public async Task SetStatus_SetsThePublicationTimeOnlyWhenPublished_AndBumpsTheRevision(TournamentDrawStatus status)
    {
        var (tournamentId, organizationId) = await _store.AddTournamentAsync();
        var created = await _store.Repository().SaveDraftAsync(Draft(tournamentId, organizationId, Knockout4()), null);
        _store.Clock.UtcNow = Now.AddMinutes(1);

        var updated = await _store.Repository().SetStatusAsync(created.Version, status);

        Assert.Equal((status, 1), (updated.Status, updated.Revision));
        Assert.Equal(status == TournamentDrawStatus.Published ? Now.AddMinutes(1) : null, updated.PublishedAtUtc);
        AssertUtc(Now.AddMinutes(1), updated.UpdatedAtUtc);
        AssertUtc(Now, updated.CreatedAtUtc);
        var row = (await _store.DrawRowAsync(tournamentId))!;
        Assert.Equal((status == TournamentDrawStatus.Published ? "published" : "draft", 1), (row.Status, row.Revision));
    }

    [Fact]
    public async Task SetStatus_UndefinedStatus_IsRejectedBeforeAnyWrite()
    {
        var (tournamentId, organizationId) = await _store.AddTournamentAsync();
        var created = await _store.Repository().SaveDraftAsync(Draft(tournamentId, organizationId, Knockout4()), null);

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => _store.Repository().SetStatusAsync(created.Version, (TournamentDrawStatus)99));

        var row = (await _store.DrawRowAsync(tournamentId))!;
        Assert.Equal(("draft", 0), (row.Status, row.Revision));
    }

    [Fact]
    public async Task UpsertResult_StoresEveryColumn_AndTheReadsReturnThemOrderedByMatchId()
    {
        var (tournamentId, organizationId) = await _store.AddTournamentAsync();
        var courtId = await _store.AddCourtAsync(organizationId);
        var created = await _store.Repository().SaveDraftAsync(Draft(tournamentId, organizationId, Knockout4()), null);
        var published = await _store.Repository().SetStatusAsync(created.Version, TournamentDrawStatus.Published);
        _store.Clock.UtcNow = Now.AddMinutes(2);

        var second = await _store.Repository().UpsertResultAsync(published.Version, SampleResult("KO-R1-M2"), courtId);
        var first = await _store.Repository().UpsertResultAsync(
            new TournamentDrawVersion(created.Id, second.Revision), SampleResult("KO-R1-M1"), courtId);

        Assert.Equal((2, 3), (second.Revision, first.Revision));
        AssertSampleResult(first.Result, "KO-R1-M1", courtId);

        var row = (await _store.ResultRowsAsync(created.Id))[0];
        Assert.Equal(("KO-R1-M1", "completed", "home", "Central", courtId), (row.MatchId, row.Status, row.WinnerSide, row.CourtName, row.CourtId));
        Assert.Equal(
            """[{"home":7,"away":6,"tiebreak":{"home":7,"away":4}},{"home":3,"away":6,"tiebreak":null},{"home":10,"away":8,"tiebreak":null}]""",
            row.Sets.GetRawText());
        AssertUtc(Now.AddMinutes(2), row.CreatedAtUtc);

        var snapshot = (await _store.Repository().GetByTournamentIdAsync(tournamentId))!;
        Assert.Equal(3, snapshot.Draw.Revision);
        Assert.Equal(["KO-R1-M1", "KO-R1-M2"], snapshot.Results.Select(result => result.Result.MatchId));
        Assert.All(snapshot.Results, result => AssertSampleResult(result, result.Result.MatchId, courtId));
    }

    [Fact]
    public async Task UpsertResult_GoalsResult_StoresTheGoalColumns_AndEveryReadReturnsThem()
    {
        var (tournamentId, organizationId) = await _store.AddTournamentAsync();
        var draft = Draft(tournamentId, organizationId, Knockout4()) with { Scoring = new ScoringRules(kind: ScoringKind.Goals) };
        var created = await _store.Repository().SaveDraftAsync(draft, null);
        var goals = new MatchResult("KO-R1-M1", MatchStatus.Completed, winnerSide: MatchSide.Away)
        {
            Goals = new GoalScore(2, 2),
            Penalties = new GoalScore(3, 4),
        };

        var recorded = await _store.Repository().UpsertResultAsync(created.Version, goals, null);
        await _store.Repository().UpsertResultAsync(
            new TournamentDrawVersion(created.Id, recorded.Revision), SampleResult("KO-R1-M2"), null);
        await _store.Repository().SetStatusAsync(new TournamentDrawVersion(created.Id, recorded.Revision + 1), TournamentDrawStatus.Published);

        Assert.Equal((new GoalScore(2, 2), new GoalScore(3, 4)), (recorded.Result.Result.Goals, recorded.Result.Result.Penalties));
        var rows = await _store.ResultRowsAsync(created.Id);
        Assert.Equal((2, 2, 3, 4, "[]"), (rows[0].HomeGoals, rows[0].AwayGoals, rows[0].HomePenalties, rows[0].AwayPenalties, rows[0].Sets.GetRawText()));
        Assert.Equal(((int?)null, (int?)null, (int?)null, (int?)null), (rows[1].HomeGoals, rows[1].AwayGoals, rows[1].HomePenalties, rows[1].AwayPenalties));

        var snapshot = (await _store.Repository().GetByTournamentIdAsync(tournamentId))!;
        Assert.Equal(ScoringKind.Goals, snapshot.Draw.Scoring.Kind);
        var stored = snapshot.Results[0].Result;
        Assert.Equal((MatchSide.Away, new GoalScore(2, 2), new GoalScore(3, 4)), (stored.WinnerSide!.Value, stored.Goals!, stored.Penalties!));
        Assert.Equal(((GoalScore?)null, (GoalScore?)null), (snapshot.Results[1].Result.Goals, snapshot.Results[1].Result.Penalties));

        var published = (await _store.Repository().GetPublishedByTournamentIdAsync(tournamentId))!;
        Assert.Equal(ScoringKind.Goals, published.Scoring.Kind);
        Assert.Equal((new GoalScore(2, 2), new GoalScore(3, 4)), (published.Results[0].Result.Goals!, published.Results[0].Result.Penalties!));
    }

    [Fact]
    public async Task UpsertResult_Replace_KeepsTheCreationTime_AndScheduledWithoutDetailsStoresNullsAndNoSets()
    {
        var (tournamentId, organizationId) = await _store.AddTournamentAsync();
        var created = await _store.Repository().SaveDraftAsync(Draft(tournamentId, organizationId, Knockout4()), null);
        await _store.Repository().UpsertResultAsync(created.Version, SampleResult("KO-R1-M1"), null);
        _store.Clock.UtcNow = Now.AddMinutes(3);

        var cleared = await _store.Repository().UpsertResultAsync(
            new TournamentDrawVersion(created.Id, 1), new MatchResult("KO-R1-M1", MatchStatus.Scheduled), courtId: null);

        Assert.Equal(2, cleared.Revision);
        Assert.Equal((MatchStatus.Scheduled, null, null, null), (cleared.Result.Result.Status, cleared.Result.Result.WinnerSide, cleared.Result.CourtId, cleared.Result.Result.CourtName));
        Assert.Empty(cleared.Result.Result.Sets);
        Assert.Equal((null, null, null), (cleared.Result.Result.ScheduledAtUtc, cleared.Result.Result.StartedAtUtc, cleared.Result.Result.FinishedAtUtc));
        AssertUtc(Now.AddMinutes(3), cleared.Result.UpdatedAtUtc);
        var row = Assert.Single(await _store.ResultRowsAsync(created.Id));
        Assert.Equal("[]", row.Sets.GetRawText());
        Assert.Null(row.WinnerSide);
        AssertUtc(Now, row.CreatedAtUtc);
        AssertUtc(Now.AddMinutes(3), row.UpdatedAtUtc);
    }

    [Fact]
    public async Task UpsertResult_LeavesTheDrawUpdateTime_AndOnlyBumpsItsRevision()
    {
        var (tournamentId, organizationId) = await _store.AddTournamentAsync();
        var created = await _store.Repository().SaveDraftAsync(Draft(tournamentId, organizationId, Knockout4()), null);
        _store.Clock.UtcNow = Now.AddHours(1);

        await _store.Repository().UpsertResultAsync(created.Version, ScheduledAt("KO-R1-M1"), null);

        var row = (await _store.DrawRowAsync(tournamentId))!;
        Assert.Equal(1, row.Revision);
        AssertUtc(Now, row.UpdatedAtUtc);
    }

    [Fact]
    public async Task UpsertResult_LocalTimesAreConverted_UnspecifiedTimesAreUtc_AndTheReturnedTimesAreTheStoredOnes()
    {
        var (tournamentId, organizationId) = await _store.AddTournamentAsync();
        var created = await _store.Repository().SaveDraftAsync(Draft(tournamentId, organizationId, Knockout4()), null);
        var scheduled = new DateTime(2026, 10, 31, 9, 0, 0, DateTimeKind.Utc);
        var precise = new DateTime(2026, 10, 31, 9, 5, 0, DateTimeKind.Unspecified).AddTicks(1_234_567);
        _store.Clock.UtcNow = Now.AddTicks(9);
        var result = new MatchResult(
            "KO-R1-M1",
            MatchStatus.InProgress,
            [new SetScore(3, 2)],
            scheduledAtUtc: scheduled.ToLocalTime(),
            startedAtUtc: precise);

        var stored = await _store.Repository().UpsertResultAsync(created.Version, result, null);

        var expectedStart = DateTime.SpecifyKind(precise.AddTicks(-7), DateTimeKind.Utc);
        AssertUtc(scheduled, stored.Result.Result.ScheduledAtUtc!.Value);
        AssertUtc(expectedStart, stored.Result.Result.StartedAtUtc!.Value);
        AssertUtc(Now, stored.Result.UpdatedAtUtc);
        var read = Assert.Single((await _store.Repository().GetByTournamentIdAsync(tournamentId))!.Results);
        Assert.Equal(stored.Result, read with { Result = stored.Result.Result });
        AssertUtc(expectedStart, read.Result.StartedAtUtc!.Value);
        AssertUtc(scheduled, read.Result.ScheduledAtUtc!.Value);
    }

    [Fact]
    public async Task GetPublished_DraftOrOtherTournament_ReturnsNull()
    {
        var (tournamentId, organizationId) = await _store.AddTournamentAsync();
        var (otherTournamentId, _) = await _store.AddTournamentAsync();
        var created = await _store.Repository().SaveDraftAsync(Draft(tournamentId, organizationId, Knockout4()), null);

        Assert.Null(await _store.Repository().GetPublishedByTournamentIdAsync(tournamentId));

        await _store.Repository().SetStatusAsync(created.Version, TournamentDrawStatus.Published);
        Assert.Null(await _store.Repository().GetPublishedByTournamentIdAsync(otherTournamentId));
    }

    [Fact]
    public async Task GetPublished_ReturnsThePublicColumnsAndResults_WithoutCourtIds()
    {
        var (tournamentId, organizationId) = await _store.AddTournamentAsync();
        var courtId = await _store.AddCourtAsync(organizationId);
        var structure = Knockout4();
        var created = await _store.Repository().SaveDraftAsync(Draft(tournamentId, organizationId, structure), null);
        await _store.Repository().UpsertResultAsync(created.Version, SampleResult("KO-R1-M2"), courtId);
        await _store.Repository().UpsertResultAsync(new TournamentDrawVersion(created.Id, 1), SampleResult("KO-R1-M1"), courtId);
        _store.Clock.UtcNow = Now.AddMinutes(4);
        await _store.Repository().SetStatusAsync(new TournamentDrawVersion(created.Id, 2), TournamentDrawStatus.Published);

        var published = (await _store.Repository().GetPublishedByTournamentIdAsync(tournamentId))!;

        Assert.Equal(tournamentId, published.TournamentId);
        Assert.Equal(Snapshot(structure), Snapshot(published.Structure));
        Assert.Equal(new DrawOptions(Knockout: new KnockoutOptions(true)), published.Options);
        Assert.False(published.Scoring.ThirdSetSuperTiebreak);
        AssertUtc(Now.AddMinutes(4), published.PublishedAtUtc);
        AssertUtc(Now.AddMinutes(4), published.UpdatedAtUtc);
        Assert.Equal(["KO-R1-M1", "KO-R1-M2"], published.Results.Select(result => result.Result.MatchId));
        Assert.All(published.Results, result => AssertSampleResult(result, result.Result.MatchId, courtId: null));
    }

    [Theory]
    [InlineData("archived", "completed", "home")]
    [InlineData("published", "paused", "home")]
    [InlineData("published", "completed", "left")]
    public async Task Reads_StoredValuesOutsideTheContract_AreRejected(string drawStatus, string resultStatus, string winnerSide)
    {
        var (tournamentId, organizationId) = await _store.AddTournamentAsync();
        var draw = new TournamentDrawRow
        {
            Id = Guid.NewGuid(), TournamentId = tournamentId, OrganizationId = organizationId, Status = drawStatus,
            Format = "singleElimination", ParticipationFormat = "pair", RandomizationMode = "seeded", Seed = "7",
            Options = TournamentDrawJson.WriteOptions(null, ScoringRules.Default),
            Request = TournamentDrawJson.WriteRequest(Draft(tournamentId, organizationId, Knockout4()).Request, ScoringRules.Default),
            Structure = TournamentDrawJson.WriteDraw(Knockout4()),
            PublishedAtUtc = Now, CreatedAtUtc = Now, UpdatedAtUtc = Now,
        };
        var result = new TournamentDrawMatchResultRow
        {
            DrawId = draw.Id, MatchId = "KO-R1-M1", Status = resultStatus, WinnerSide = winnerSide,
            Sets = TournamentDrawJson.WriteSets([]), CreatedAtUtc = Now, UpdatedAtUtc = Now,
        };
        await _store.InsertAsync(draw, result);

        await Assert.ThrowsAsync<JsonException>(() => _store.Repository().GetByTournamentIdAsync(tournamentId));
        if (drawStatus == "published")
            await Assert.ThrowsAsync<JsonException>(() => _store.Repository().GetPublishedByTournamentIdAsync(tournamentId));
    }

    [Fact]
    public async Task UpsertResult_StoreFailure_KeepsTheDbUpdateException_WritesNothing_AndLeavesTheContextUsable()
    {
        var (tournamentId, organizationId) = await _store.AddTournamentAsync();
        var created = await _store.Repository().SaveDraftAsync(Draft(tournamentId, organizationId, Knockout4()), null);
        var repository = _store.Repository();

        // An unknown court breaks fk_tournament_draw_match_results_court: a store failure, not a write conflict.
        await Assert.ThrowsAsync<DbUpdateException>(
            () => repository.UpsertResultAsync(created.Version, ScheduledAt("KO-R1-M1"), Guid.NewGuid()));

        Assert.Equal(0, (await _store.DrawRowAsync(tournamentId))!.Revision);
        Assert.Empty(await _store.ResultRowsAsync(created.Id));
        var recorded = await repository.UpsertResultAsync(created.Version, ScheduledAt("KO-R1-M1"), null);
        Assert.Equal(1, recorded.Revision);
    }

    public static TheoryData<DatabaseError> NonConflictErrors() => new()
    {
        DatabaseError.Unknown,
        new DatabaseError(DatabaseErrorKind.UniqueViolation, null),
        new DatabaseError(DatabaseErrorKind.UniqueViolation, "ux_some_other_index"),
        new DatabaseError(DatabaseErrorKind.ForeignKeyViolation, "ux_tournament_draws_tournament"),
    };

    [Theory]
    [MemberData(nameof(NonConflictErrors))]
    public async Task Writes_FailuresOutsideTheDrawKeys_AreNotWriteConflicts(DatabaseError classified)
    {
        var (tournamentId, organizationId) = await _store.AddTournamentAsync();
        var created = await _store.Repository().SaveDraftAsync(Draft(tournamentId, organizationId, Knockout4()), null);

        await Assert.ThrowsAsync<DbUpdateException>(() => _store.Repository(new FixedClassifier(classified))
            .UpsertResultAsync(created.Version, ScheduledAt("KO-R1-M1"), Guid.NewGuid()));
    }

    [Fact]
    public async Task Writes_NullArguments_AreRejected()
    {
        var repository = _store.Repository();
        var version = new TournamentDrawVersion(Guid.NewGuid(), 0);

        await Assert.ThrowsAsync<ArgumentNullException>(() => repository.SaveDraftAsync(null!, null));
        await Assert.ThrowsAsync<ArgumentNullException>(() => repository.SetStatusAsync(null!, TournamentDrawStatus.Draft));
        await Assert.ThrowsAsync<ArgumentNullException>(() => repository.DeleteDraftAsync(null!));
        await Assert.ThrowsAsync<ArgumentNullException>(() => repository.UpsertResultAsync(null!, ScheduledAt("KO-R1-M1"), null));
        await Assert.ThrowsAsync<ArgumentNullException>(() => repository.UpsertResultAsync(version, null!, null));
    }

    [Fact]
    public void PostgreSqlProvider_RegistersTheEfCoreDrawRepository()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Persistence:Provider"] = "PostgreSql",
                ["ConnectionStrings:ZonarHub"] = "Host=db.example.test;Database=zonarhub;Username=app",
            })
            .Build();
        using var provider = new ServiceCollection()
            .AddSingleton<IClock>(new TestClock(Now))
            .AddPersistence(configuration)
            .BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
        using var scope = provider.CreateScope();

        var repository = scope.ServiceProvider.GetRequiredService<ITournamentDrawRepository>();

        Assert.IsType<TournamentDrawRepository>(repository);
        using var otherScope = provider.CreateScope();
        Assert.NotSame(repository, otherScope.ServiceProvider.GetRequiredService<ITournamentDrawRepository>());
        Assert.Same(repository, scope.ServiceProvider.GetRequiredService<ITournamentDrawRepository>());
    }

    private static MatchResult SampleResult(string matchId) => new(
        matchId,
        MatchStatus.Completed,
        [new SetScore(7, 6, new TiebreakScore(7, 4)), new SetScore(3, 6), new SetScore(10, 8)],
        MatchSide.Home,
        "Central",
        new DateTime(2026, 10, 31, 9, 0, 0, DateTimeKind.Utc),
        new DateTime(2026, 10, 31, 9, 5, 0, DateTimeKind.Utc),
        new DateTime(2026, 10, 31, 10, 35, 0, DateTimeKind.Utc));

    private static void AssertSampleResult(TournamentDrawMatchResult stored, string matchId, Guid? courtId)
    {
        var expected = SampleResult(matchId);
        var result = stored.Result;
        Assert.Equal((expected.MatchId, expected.Status, expected.WinnerSide, expected.CourtName), (result.MatchId, result.Status, result.WinnerSide, result.CourtName));
        Assert.Equal(expected.Sets, result.Sets);
        AssertUtc(expected.ScheduledAtUtc!.Value, result.ScheduledAtUtc!.Value);
        AssertUtc(expected.StartedAtUtc!.Value, result.StartedAtUtc!.Value);
        AssertUtc(expected.FinishedAtUtc!.Value, result.FinishedAtUtc!.Value);
        Assert.Equal(courtId, stored.CourtId);
        Assert.Equal(DateTimeKind.Utc, stored.UpdatedAtUtc.Kind);
    }

    private static void AssertUtc(DateTime expected, DateTime actual)
    {
        Assert.Equal(DateTimeKind.Utc, actual.Kind);
        Assert.Equal(expected, actual);
    }
}
