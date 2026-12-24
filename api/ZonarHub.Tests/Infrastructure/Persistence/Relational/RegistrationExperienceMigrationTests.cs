using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace ZonarHub.Tests.Infrastructure.Persistence.Relational;

/// <summary>
/// Migration <c>AddCategoryToleranceAndPlayerApproval</c> on a database that already holds a tournament and a player:
/// the tournament gets a category tolerance of 0 and the player stays approved (<c>active</c>) without a pending time.
/// </summary>
[Collection(PostgreSqlCollection.Name)]
public sealed class RegistrationExperienceMigrationTests(PostgreSqlFixture fixture)
{
    private const string PreviousMigration = "20261224030119_AddIntegrationApiKeys";

    [Fact]
    public async Task Migrate_ExistingTournamentAndPlayer_GetToleranceZeroAndAnActiveStatus()
    {
        var connectionString = await fixture.CreateEmptyDatabaseAsync();
        var (organization, tournament, player) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        await using (var before = PostgreSqlFixture.CreateContext(connectionString))
        {
            await before.GetService<IMigrator>().MigrateAsync(PreviousMigration);
            await before.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO organizations (id, tenant_id, display_name, type, is_active, created_by_user_id, created_at_utc, updated_at_utc, public_profile_enabled)
                VALUES ({organization}, {Guid.NewGuid()}, 'Org', 'club', true, {Guid.NewGuid()}, now(), now(), false);
                INSERT INTO tournaments (id, organization_id, sport_id, name, start_date, end_date, is_active, created_at_utc, updated_at_utc, selected_court_ids, is_public, registrations_closed)
                VALUES ({tournament}, {organization}, {TestRows.PadelSportId}, 'Open', DATE '2027-01-10', DATE '2027-01-12', true, now(), now(), '[]', false, false);
                INSERT INTO players (id, organization_id, first_name, last_name, is_active, created_at_utc, updated_at_utc)
                VALUES ({player}, {organization}, 'Ana', 'Gil', true, now(), now());
                """);
        }

        await using var after = PostgreSqlFixture.CreateContext(connectionString);
        await after.Database.MigrateAsync();

        Assert.Equal(0, (await after.Tournaments.AsNoTracking().SingleAsync(t => t.Id == tournament)).CategoryTolerance);
        var stored = await after.Players.AsNoTracking().SingleAsync(p => p.Id == player);
        Assert.Equal(("active", (DateTime?)null), (stored.Status, stored.PendingSinceUtc));
        Assert.Empty(await after.Database.GetPendingMigrationsAsync());
        Assert.Contains("20261224044051_AddCategoryToleranceAndPlayerApproval", after.Database.GetAppliedMigrations());
    }
}
