using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using ZonarHub.Infrastructure.Persistence.Relational.Rows;

namespace ZonarHub.Tests.Infrastructure.Persistence.Relational;

/// <summary>
/// Migration <c>AddTeams</c> on a database that already holds a tournament with a registration: both keep their data with no
/// team size and no team, and a team with a member can then be stored and referenced by the registration.
/// </summary>
[Collection(PostgreSqlCollection.Name)]
public sealed class TeamsMigrationTests(PostgreSqlFixture fixture)
{
    private const string PreviousMigration = "20261224172106_AddRegistrationAvailability";

    [Fact]
    public async Task Migrate_ExistingTournamentAndRegistration_HaveNoTeam_AndAcceptATeam()
    {
        var connectionString = await fixture.CreateEmptyDatabaseAsync();
        var (organization, tournament, registration, player) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        await using (var before = PostgreSqlFixture.CreateContext(connectionString))
        {
            await before.GetService<IMigrator>().MigrateAsync(PreviousMigration);
            await before.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO organizations (id, tenant_id, display_name, type, is_active, created_by_user_id, created_at_utc, updated_at_utc, public_profile_enabled)
                VALUES ({organization}, {Guid.NewGuid()}, 'Org', 'club', true, {Guid.NewGuid()}, now(), now(), false);
                INSERT INTO tournaments (id, organization_id, sport_id, name, start_date, end_date, is_active, created_at_utc, updated_at_utc, selected_court_ids, is_public, registrations_closed, category_tolerance)
                VALUES ({tournament}, {organization}, {TestRows.PadelSportId}, 'Open', DATE '2027-01-10', DATE '2027-01-12', true, now(), now(), '[]', false, false, 0);
                INSERT INTO tournament_registrations (id, tournament_id, organization_id, status, source, payment_status, public_name_consent, requires_gender_review, is_active, revision, created_at_utc, updated_at_utc)
                VALUES ({registration}, {tournament}, {organization}, 'pending', 'admin', 'not_required', false, false, true, 2, now(), now());
                INSERT INTO players (id, organization_id, first_name, last_name, is_active, created_at_utc, updated_at_utc, status)
                VALUES ({player}, {organization}, 'Ana', 'Gil', true, now(), now(), 'active');
                """);
        }

        await using (var after = PostgreSqlFixture.CreateContext(connectionString))
        {
            await after.Database.MigrateAsync();

            var storedTournament = await after.Tournaments.AsNoTracking().SingleAsync(t => t.Id == tournament);
            Assert.Equal(((int?)null, (int?)null), (storedTournament.TeamMinMembers, storedTournament.TeamMaxMembers));
            var stored = await after.TournamentRegistrations.SingleAsync(r => r.Id == registration);
            Assert.Equal(((Guid?)null, "pending", 2), (stored.TeamId, stored.Status, stored.Revision));
            Assert.Empty(await after.Database.GetPendingMigrationsAsync());
            var migrations = after.Database.GetMigrations().ToList();
            Assert.EndsWith("_AddTeams", migrations[migrations.IndexOf(PreviousMigration) + 1], StringComparison.Ordinal);

            var team = Guid.NewGuid();
            after.Teams.Add(new TeamRow
            {
                Id = team, OrganizationId = organization, SportId = TestRows.PadelSportId, Name = "Halcones", NameNormalized = "halcones",
                IsActive = true, Status = "active", CaptainPlayerId = player, CreatedAtUtc = DateTime.UtcNow, UpdatedAtUtc = DateTime.UtcNow,
            });
            after.TeamMembers.Add(new TeamMemberRow { TeamId = team, PlayerId = player, Position = 1 });
            stored.TeamId = team;
            await after.SaveChangesAsync();
        }

        await using var reader = PostgreSqlFixture.CreateContext(connectionString);
        Assert.NotNull((await reader.TournamentRegistrations.AsNoTracking().SingleAsync(r => r.Id == registration)).TeamId);
        Assert.Equal(player, (await reader.TeamMembers.AsNoTracking().SingleAsync()).PlayerId);
    }
}
