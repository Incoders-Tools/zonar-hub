using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace ZonarHub.Tests.Infrastructure.Persistence.Relational;

/// <summary>
/// Migration <c>AddGoalScoring</c> on a database that already holds a draw with a set result: every sport gets a scoring
/// kind (football and rugby goals, the rest sets), the stored result keeps working with empty goal columns, and goal
/// results can then be stored.
/// </summary>
[Collection(PostgreSqlCollection.Name)]
public sealed class GoalScoringMigrationTests(PostgreSqlFixture fixture)
{
    private const string PreviousMigration = "20261225003552_AddMatchScheduling";
    private const string Empty = "{}";

    [Fact]
    public async Task Migrate_ExistingSportsAndResults_GetTheScoringKindAndEmptyGoals()
    {
        var connectionString = await fixture.CreateEmptyDatabaseAsync();
        var (organization, tournament, draw) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        await using (var before = PostgreSqlFixture.CreateContext(connectionString))
        {
            await before.GetService<IMigrator>().MigrateAsync(PreviousMigration);
            await before.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO sports (id, name, key, icon, icon_source, modality_ids, sort_order, is_active, created_at_utc, updated_at_utc)
                VALUES ({Guid.NewGuid()}, 'Hockey', 'hockey', 'h', 'unicode', '[]', 9, true, now(), now());
                INSERT INTO organizations (id, tenant_id, display_name, type, is_active, created_by_user_id, created_at_utc, updated_at_utc, public_profile_enabled)
                VALUES ({organization}, {Guid.NewGuid()}, 'Org', 'club', true, {Guid.NewGuid()}, now(), now(), false);
                INSERT INTO tournaments (id, organization_id, sport_id, name, start_date, end_date, is_active, created_at_utc, updated_at_utc, selected_court_ids, is_public, registrations_closed, category_tolerance, match_duration_minutes)
                VALUES ({tournament}, {organization}, {TestRows.PadelSportId}, 'Open', DATE '2027-01-10', DATE '2027-01-12', true, now(), now(), '[]', false, false, 0, 90);
                INSERT INTO tournament_draws (id, tournament_id, organization_id, status, format, participation_format, randomization_mode, seed, request, options, structure, created_at_utc, updated_at_utc, revision)
                VALUES ({draw}, {tournament}, {organization}, 'draft', 'singleElimination', 'pair', 'seeded', '7', {Empty}, {Empty}, {Empty}, now(), now(), 1);
                INSERT INTO tournament_draw_match_results (draw_id, match_id, status, sets, winner_side, created_at_utc, updated_at_utc)
                VALUES ({draw}, 'KO-R1-M1', 'completed', '[]', 'home', now(), now());
                """);
        }

        await using (var after = PostgreSqlFixture.CreateContext(connectionString))
        {
            await after.Database.MigrateAsync();

            Assert.Empty(await after.Database.GetPendingMigrationsAsync());
            var migrations = after.Database.GetMigrations().ToList();
            Assert.EndsWith("_AddGoalScoring", migrations[migrations.IndexOf(PreviousMigration) + 1], StringComparison.Ordinal);
            Assert.Equal(
                [("futbol", "goals"), ("hockey", "sets"), ("padel", "sets"), ("pickleball", "sets"), ("rugby", "goals"), ("tenis", "sets")],
                (await after.Sports.AsNoTracking().OrderBy(s => s.Key).ToListAsync()).Select(s => (s.Key, s.ScoringKind)));

            var result = await after.TournamentDrawMatchResults.SingleAsync();
            Assert.Equal(((int?)null, (int?)null, (int?)null, (int?)null), (result.HomeGoals, result.AwayGoals, result.HomePenalties, result.AwayPenalties));
            (result.HomeGoals, result.AwayGoals, result.HomePenalties, result.AwayPenalties) = (1, 1, 4, 3);
            await after.SaveChangesAsync();
        }

        await using var reader = PostgreSqlFixture.CreateContext(connectionString);
        var stored = await reader.TournamentDrawMatchResults.AsNoTracking().SingleAsync();
        Assert.Equal(((int?)1, (int?)1, (int?)4, (int?)3), (stored.HomeGoals, stored.AwayGoals, stored.HomePenalties, stored.AwayPenalties));
    }
}
