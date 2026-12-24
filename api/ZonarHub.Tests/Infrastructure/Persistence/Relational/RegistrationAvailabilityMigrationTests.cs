using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using ZonarHub.Infrastructure.Persistence.Relational.Rows;

namespace ZonarHub.Tests.Infrastructure.Persistence.Relational;

/// <summary>
/// Migration <c>AddRegistrationAvailability</c> on a database that already holds a registration: the registration keeps
/// its data with a null availability, and a document written afterwards reads back as stored.
/// </summary>
[Collection(PostgreSqlCollection.Name)]
public sealed class RegistrationAvailabilityMigrationTests(PostgreSqlFixture fixture)
{
    private const string PreviousMigration = "20261224044051_AddCategoryToleranceAndPlayerApproval";

    [Fact]
    public async Task Migrate_ExistingRegistration_HasNoAvailability_AndAcceptsADocument()
    {
        var connectionString = await fixture.CreateEmptyDatabaseAsync();
        var (organization, tournament, registration) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        await using (var before = PostgreSqlFixture.CreateContext(connectionString))
        {
            await before.GetService<IMigrator>().MigrateAsync(PreviousMigration);
            await before.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO organizations (id, tenant_id, display_name, type, is_active, created_by_user_id, created_at_utc, updated_at_utc, public_profile_enabled)
                VALUES ({organization}, {Guid.NewGuid()}, 'Org', 'club', true, {Guid.NewGuid()}, now(), now(), false);
                INSERT INTO tournaments (id, organization_id, sport_id, name, start_date, end_date, is_active, created_at_utc, updated_at_utc, selected_court_ids, is_public, registrations_closed, category_tolerance)
                VALUES ({tournament}, {organization}, {TestRows.PadelSportId}, 'Open', DATE '2027-01-10', DATE '2027-01-12', true, now(), now(), '[]', false, false, 0);
                INSERT INTO tournament_registrations (id, tournament_id, organization_id, status, source, payment_status, public_name_consent, requires_gender_review, is_active, revision, created_at_utc, updated_at_utc)
                VALUES ({registration}, {tournament}, {organization}, 'pending', 'admin', 'not_required', false, false, true, 4, now(), now());
                """);
        }

        await using (var after = PostgreSqlFixture.CreateContext(connectionString))
        {
            await after.Database.MigrateAsync();

            var stored = await after.TournamentRegistrations.SingleAsync(r => r.Id == registration);
            Assert.Null(stored.Availability);
            Assert.Equal(("pending", 4), (stored.Status, stored.Revision));
            Assert.Empty(await after.Database.GetPendingMigrationsAsync());
            var migrations = after.Database.GetMigrations().ToList();
            Assert.Equal("20261224172106_AddRegistrationAvailability", migrations[migrations.IndexOf(PreviousMigration) + 1]);

            stored.Availability = new RegistrationAvailabilityDocument
            {
                Kind = "unavailable",
                Windows = [new AvailabilityWindowDocument { Date = "2027-01-10", Start = "18:00", End = "21:00" }],
            };
            await after.SaveChangesAsync();
        }

        await using var reader = PostgreSqlFixture.CreateContext(connectionString);
        var text = await reader.Database
            .SqlQuery<string>($"SELECT availability AS \"Value\" FROM tournament_registrations WHERE id = {registration}")
            .SingleAsync();
        Assert.Equal("""{"kind":"unavailable","windows":[{"date":"2027-01-10","start":"18:00","end":"21:00"}]}""", text);
        var document = (await reader.TournamentRegistrations.AsNoTracking().SingleAsync(r => r.Id == registration)).Availability!;
        Assert.Equal(("unavailable", "2027-01-10", "18:00", "21:00"), (document.Kind, document.Windows[0].Date, document.Windows[0].Start, document.Windows[0].End));
    }
}
