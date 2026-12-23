using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace ZonarHub.Tests.Infrastructure.Persistence.Relational;

/// <summary>
/// Migration <c>AddRegistrationClosingAndSeedRanks</c> on a database that already holds tournaments and registrations:
/// every existing tournament stays open (<c>registrations_closed</c> false, no close time) and every existing registration
/// stays unseeded.
/// </summary>
[Collection(PostgreSqlCollection.Name)]
public sealed class RegistrationClosingAndSeedsMigrationTests(PostgreSqlFixture fixture)
{
    private const string PreviousMigration = "20261222230603_LinkSportModalitiesAndLocalizeRuleSets";

    [Fact]
    public async Task Migrate_ExistingRows_StayOpenAndUnseeded()
    {
        var connectionString = await fixture.CreateEmptyDatabaseAsync();
        var (organization, tournament, registration) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        await using (var before = PostgreSqlFixture.CreateContext(connectionString))
        {
            await before.GetService<IMigrator>().MigrateAsync(PreviousMigration);
            await before.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO organizations (id, tenant_id, display_name, type, is_active, created_by_user_id, created_at_utc, updated_at_utc, public_profile_enabled)
                VALUES ({organization}, {Guid.NewGuid()}, 'Org', 'club', true, {Guid.NewGuid()}, now(), now(), false);
                INSERT INTO tournaments (id, organization_id, sport_id, name, start_date, end_date, is_active, created_at_utc, updated_at_utc, selected_court_ids, is_public)
                VALUES ({tournament}, {organization}, {TestRows.PadelSportId}, 'Open', DATE '2027-01-10', DATE '2027-01-12', true, now(), now(), '[]', false);
                INSERT INTO tournament_registrations (id, tournament_id, organization_id, status, source, payment_status, public_name_consent, is_active, revision, created_at_utc, updated_at_utc)
                VALUES ({registration}, {tournament}, {organization}, 'confirmed', 'admin', 'notRequired', false, true, 0, now(), now());
                """);
        }

        await using var after = PostgreSqlFixture.CreateContext(connectionString);
        await after.Database.MigrateAsync();

        var storedTournament = await after.Tournaments.AsNoTracking().SingleAsync(t => t.Id == tournament);
        var storedRegistration = await after.TournamentRegistrations.AsNoTracking().SingleAsync(r => r.Id == registration);
        Assert.Equal((false, (DateTime?)null), (storedTournament.RegistrationsClosed, storedTournament.RegistrationsClosedAtUtc));
        Assert.Null(storedRegistration.SeedRank);
        Assert.Empty(await after.Database.GetPendingMigrationsAsync());
    }
}
