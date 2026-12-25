using Microsoft.EntityFrameworkCore;
using ZonarHub.Application.Abstractions;
using ZonarHub.Domain.Draws;
using ZonarHub.Domain.Scheduling;
using ZonarHub.Infrastructure.Persistence.Relational.PostgreSql;
using ZonarHub.Infrastructure.Persistence.Relational.Repositories.Draws;
using ZonarHub.Infrastructure.Persistence.Relational.Repositories.VenueAndTournament;
using static ZonarHub.Tests.Domain.Draws.DrawTestData;
using static ZonarHub.Tests.Infrastructure.Persistence.Relational.Repositories.Draws.DrawStore;

namespace ZonarHub.Tests.Infrastructure.Persistence.Relational.Repositories.Draws;

/// <summary>
/// EF Core store of the court slots and match schedule (S2, S5 of <c>match-scheduling.md</c>) on PostgreSQL, the
/// draw store keeping the schedule consistent with the draw, the cascades and the tournament's match duration column.
/// </summary>
[Collection(PostgreSqlCollection.Name)]
public sealed class TournamentScheduleRepositoryTests(PostgreSqlFixture fixture) : IAsyncLifetime
{
    private static readonly DateOnly Day1 = new(2027, 1, 10);
    private static readonly DateOnly Day2 = new(2027, 1, 11);

    private DrawStore _store = null!;

    public async Task InitializeAsync() => _store = await CreateAsync(fixture, GetType());

    public async Task DisposeAsync() => await _store.DisposeAsync();

    [Fact]
    public async Task ReplaceSlots_StoresTheWholeSet_AndAnotherReplaceOrAnEmptyOneOverwritesIt()
    {
        var (tournamentId, organizationId) = await _store.AddTournamentAsync();
        var (courtA, courtB) = (await _store.AddCourtAsync(organizationId), await _store.AddCourtAsync(organizationId));
        var first = new[]
        {
            new CourtSlot(courtA, Day2, T(9, 0), T(13, 0)),
            new CourtSlot(courtA, Day1, T(18, 30), T(23, 59)),
        };

        await Schedules().ReplaceSlotsAsync(tournamentId, first);
        var read = await Schedules().ListSlotsAsync(tournamentId);
        await Schedules().ReplaceSlotsAsync(tournamentId, [new CourtSlot(courtB, Day1, T(9, 0), T(10, 0))]);
        var replaced = await Schedules().ListSlotsAsync(tournamentId);
        await Schedules().ReplaceSlotsAsync(tournamentId, []);

        Assert.Equal([first[1], first[0]], read);
        Assert.Equal([new CourtSlot(courtB, Day1, T(9, 0), T(10, 0))], replaced);
        Assert.Empty(await Schedules().ListSlotsAsync(tournamentId));
    }

    [Fact]
    public async Task ReplaceEntries_UpdatesKeptMatches_DeletesTheOthers_AndInsertsNewOnes()
    {
        var (tournamentId, organizationId) = await _store.AddTournamentAsync();
        var court = await _store.AddCourtAsync(organizationId);
        await Schedules().ReplaceEntriesAsync(tournamentId,
        [
            new ScheduledMatch("KO-R1-M1", court, Day1, T(9, 0), T(10, 30), Locked: true),
            new ScheduledMatch("KO-R1-M2", court, Day1, T(10, 30), T(12, 0)),
        ]);

        await Schedules().ReplaceEntriesAsync(tournamentId,
        [
            new ScheduledMatch("KO-R2-M1", court, Day2, T(9, 0), T(10, 30)),
            new ScheduledMatch("KO-R1-M1", court, Day1, T(11, 0), T(12, 30)),
        ]);

        Assert.Equal(
            [
                new ScheduledMatch("KO-R1-M1", court, Day1, T(11, 0), T(12, 30)),
                new ScheduledMatch("KO-R2-M1", court, Day2, T(9, 0), T(10, 30)),
            ],
            await Schedules().ListEntriesAsync(tournamentId));
        await using var context = _store.Context();
        Assert.All(await context.TournamentMatchSchedules.AsNoTracking().ToListAsync(), row =>
            Assert.Equal((DateTimeKind.Utc, Now), (row.UpdatedAtUtc.Kind, row.UpdatedAtUtc)));
    }

    [Fact]
    public async Task UpsertAndDeleteEntry_ChangeOnlyThatMatch()
    {
        var (tournamentId, organizationId) = await _store.AddTournamentAsync();
        var (other, _) = await _store.AddTournamentAsync();
        var court = await _store.AddCourtAsync(organizationId);
        var kept = new ScheduledMatch("KO-R1-M2", court, Day1, T(9, 0), T(10, 0));
        await Schedules().UpsertEntryAsync(tournamentId, kept);
        await Schedules().UpsertEntryAsync(other, new ScheduledMatch("KO-R1-M1", court, Day1, T(9, 0), T(10, 0)));

        await Schedules().UpsertEntryAsync(tournamentId, new ScheduledMatch("KO-R1-M1", court, Day1, T(9, 0), T(10, 0)));
        await Schedules().UpsertEntryAsync(tournamentId, new ScheduledMatch("KO-R1-M1", court, Day2, T(20, 15), T(21, 45), Locked: true));
        var upserted = await Schedules().ListEntriesAsync(tournamentId);
        await Schedules().DeleteEntryAsync(tournamentId, "KO-R1-M1");
        await Schedules().DeleteEntryAsync(tournamentId, "KO-R1-M1");

        Assert.Equal([kept, new ScheduledMatch("KO-R1-M1", court, Day2, T(20, 15), T(21, 45), Locked: true)], upserted);
        Assert.Equal([kept], await Schedules().ListEntriesAsync(tournamentId));
        Assert.Single(await Schedules().ListEntriesAsync(other));
    }

    [Fact]
    public async Task SaveDraft_DeletesTheEntriesOfMatchesTheNewStructureLacksOrThatAreByes_AndKeepsTheOthers()
    {
        var (tournamentId, organizationId) = await _store.AddTournamentAsync();
        var court = await _store.AddCourtAsync(organizationId);
        var saved = await _store.Repository().SaveDraftAsync(Draft(tournamentId, organizationId, Knockout4()), expected: null);
        await Schedules().ReplaceEntriesAsync(tournamentId,
        [
            new ScheduledMatch("KO-R1-M1", court, Day1, T(9, 0), T(10, 0)),
            new ScheduledMatch("KO-R1-M2", court, Day1, T(10, 0), T(11, 0)),
            new ScheduledMatch("KO-R2-M1", court, Day1, T(11, 0), T(12, 0), Locked: true),
        ]);
        var withBye = Generate(SingleElimination(Participants(3, i => i), RandomizationPolicy.Seeded(3)));
        var bye = withBye.Phases.Single().Matches.Single(match => match.IsBye).Id;

        await _store.Repository().SaveDraftAsync(Draft(tournamentId, organizationId, withBye), saved.Version);

        Assert.Equal(
            new[] { "KO-R1-M1", "KO-R1-M2", "KO-R2-M1" }.Where(id => id != bye),
            (await Schedules().ListEntriesAsync(tournamentId)).Select(entry => entry.MatchId));
    }

    [Fact]
    public async Task DeleteDraft_DeletesEveryEntry_AndKeepsTheSlots()
    {
        var (tournamentId, organizationId) = await _store.AddTournamentAsync();
        var court = await _store.AddCourtAsync(organizationId);
        var saved = await _store.Repository().SaveDraftAsync(Draft(tournamentId, organizationId, Knockout4()), expected: null);
        await Schedules().ReplaceSlotsAsync(tournamentId, [new CourtSlot(court, Day1, T(9, 0), T(13, 0))]);
        await Schedules().ReplaceEntriesAsync(tournamentId, [new ScheduledMatch("KO-R1-M1", court, Day1, T(9, 0), T(10, 0))]);

        await _store.Repository().DeleteDraftAsync(saved.Version);

        Assert.Empty(await Schedules().ListEntriesAsync(tournamentId));
        Assert.Single(await Schedules().ListSlotsAsync(tournamentId));
    }

    [Fact]
    public async Task UpsertResult_LeavesTheScheduleAsItIs()
    {
        var (tournamentId, organizationId) = await _store.AddTournamentAsync();
        var court = await _store.AddCourtAsync(organizationId);
        var saved = await _store.Repository().SaveDraftAsync(Draft(tournamentId, organizationId, Knockout4()), expected: null);
        var entry = new ScheduledMatch("KO-R1-M1", court, Day1, T(9, 0), T(10, 0), Locked: true);
        await Schedules().ReplaceEntriesAsync(tournamentId, [entry]);

        await _store.Repository().UpsertResultAsync(saved.Version, Decided("KO-R1-M1"), courtId: null);

        Assert.Equal([entry], await Schedules().ListEntriesAsync(tournamentId));
    }

    [Fact]
    public async Task DeletingTheCourtOrTheTournament_DeletesItsSlotsAndEntries()
    {
        var (tournamentId, organizationId) = await _store.AddTournamentAsync();
        var (gone, kept) = (await _store.AddCourtAsync(organizationId), await _store.AddCourtAsync(organizationId));
        await Schedules().ReplaceSlotsAsync(tournamentId, [new CourtSlot(gone, Day1, T(9, 0), T(13, 0)), new CourtSlot(kept, Day1, T(9, 0), T(13, 0))]);
        await Schedules().ReplaceEntriesAsync(tournamentId,
            [new ScheduledMatch("KO-R1-M1", gone, Day1, T(9, 0), T(10, 0)), new ScheduledMatch("KO-R1-M2", kept, Day1, T(9, 0), T(10, 0))]);

        await using (var context = _store.Context())
            await context.Courts.Where(court => court.Id == gone).ExecuteDeleteAsync();
        var afterCourt = (await Schedules().ListSlotsAsync(tournamentId), await Schedules().ListEntriesAsync(tournamentId));
        await using (var context = _store.Context())
            await context.Tournaments.Where(tournament => tournament.Id == tournamentId).ExecuteDeleteAsync();

        Assert.Equal([kept], afterCourt.Item1.Select(slot => slot.CourtId));
        Assert.Equal(["KO-R1-M2"], afterCourt.Item2.Select(entry => entry.MatchId));
        Assert.Empty(await Schedules().ListSlotsAsync(tournamentId));
        Assert.Empty(await Schedules().ListEntriesAsync(tournamentId));
    }

    [Fact]
    public async Task TournamentAdminRepository_StoresAndReadsTheMatchDuration()
    {
        var (tournamentId, _) = await _store.AddTournamentAsync();
        var admin = new TournamentAdminRepository(_store.Context(), new NpgsqlDatabaseErrorClassifier());
        var stored = await admin.GetByIdAsync(tournamentId);

        var updated = await admin.UpdateAsync(stored! with { MatchDurationMinutes = 75 });

        Assert.Equal(75, updated.MatchDurationMinutes);
        Assert.Equal(75, (await new TournamentAdminRepository(_store.Context(), new NpgsqlDatabaseErrorClassifier()).GetByIdAsync(tournamentId))!.MatchDurationMinutes);
    }

    private ITournamentScheduleRepository Schedules() => new TournamentScheduleRepository(_store.Context(), _store.Clock);

    private static TimeOnly T(int hour, int minute) => new(hour, minute);
}
