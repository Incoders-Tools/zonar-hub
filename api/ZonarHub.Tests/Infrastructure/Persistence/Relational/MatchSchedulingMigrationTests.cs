using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using ZonarHub.Infrastructure.Persistence.Relational.Rows;

namespace ZonarHub.Tests.Infrastructure.Persistence.Relational;

/// <summary>
/// Migration <c>AddMatchScheduling</c> on a database that already holds a tournament with a court: the tournament gets
/// the default match duration of 90 minutes, and court slots and schedule entries can then be stored for it.
/// </summary>
[Collection(PostgreSqlCollection.Name)]
public sealed class MatchSchedulingMigrationTests(PostgreSqlFixture fixture)
{
    private const string PreviousMigration = "20261224221750_AddTeams";

    [Fact]
    public async Task Migrate_ExistingTournament_GetsTheDefaultDuration_AndAcceptsSlotsAndEntries()
    {
        var connectionString = await fixture.CreateEmptyDatabaseAsync();
        var (organization, tournament, complex, court) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        await using (var before = PostgreSqlFixture.CreateContext(connectionString))
        {
            await before.GetService<IMigrator>().MigrateAsync(PreviousMigration);
            await before.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO organizations (id, tenant_id, display_name, type, is_active, created_by_user_id, created_at_utc, updated_at_utc, public_profile_enabled)
                VALUES ({organization}, {Guid.NewGuid()}, 'Org', 'club', true, {Guid.NewGuid()}, now(), now(), false);
                INSERT INTO tournaments (id, organization_id, sport_id, name, start_date, end_date, is_active, created_at_utc, updated_at_utc, selected_court_ids, is_public, registrations_closed, category_tolerance)
                VALUES ({tournament}, {organization}, {TestRows.PadelSportId}, 'Open', DATE '2027-01-10', DATE '2027-01-12', true, now(), now(), '[]', false, false, 0);
                INSERT INTO complexes (id, organization_id, name, address, is_active, created_at_utc, updated_at_utc, sort_order, preponderance)
                VALUES ({complex}, {organization}, 'Club', 'Street 1', true, now(), now(), 0, 0);
                INSERT INTO courts (id, complex_id, name, is_active, created_at_utc, is_indoor)
                VALUES ({court}, {complex}, 'Cancha 1', true, now(), false);
                """);
        }

        await using (var after = PostgreSqlFixture.CreateContext(connectionString))
        {
            await after.Database.MigrateAsync();

            var stored = await after.Tournaments.AsNoTracking().SingleAsync(t => t.Id == tournament);
            Assert.Equal(90, stored.MatchDurationMinutes);
            Assert.Empty(await after.Database.GetPendingMigrationsAsync());
            var migrations = after.Database.GetMigrations().ToList();
            Assert.EndsWith("_AddMatchScheduling", migrations[migrations.IndexOf(PreviousMigration) + 1], StringComparison.Ordinal);

            after.TournamentCourtSlots.Add(new TournamentCourtSlotRow
            {
                Id = Guid.NewGuid(), TournamentId = tournament, CourtId = court, Date = new DateOnly(2027, 1, 10),
                StartTime = new TimeOnly(9, 0), EndTime = new TimeOnly(13, 0),
            });
            after.TournamentMatchSchedules.Add(new TournamentMatchScheduleRow
            {
                TournamentId = tournament, MatchId = "KO-R1-M1", CourtId = court, Date = new DateOnly(2027, 1, 10),
                StartTime = new TimeOnly(9, 0), EndTime = new TimeOnly(10, 30), Locked = true, UpdatedAtUtc = DateTime.UtcNow,
            });
            await after.SaveChangesAsync();
        }

        await using var reader = PostgreSqlFixture.CreateContext(connectionString);
        Assert.Equal(new TimeOnly(13, 0), (await reader.TournamentCourtSlots.AsNoTracking().SingleAsync()).EndTime);
        var entry = await reader.TournamentMatchSchedules.AsNoTracking().SingleAsync();
        Assert.Equal(("KO-R1-M1", new TimeOnly(10, 30), true), (entry.MatchId, entry.EndTime, entry.Locked));
    }
}
