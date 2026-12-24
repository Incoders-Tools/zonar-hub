using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace ZonarHub.Tests.Infrastructure.Persistence.Relational;

/// <summary>
/// Migration <c>AddGenderScopesAndRegistrationGenderReview</c> on a database that already holds genders, players and
/// registrations: <c>mixed</c> stops applying to players, the new <c>unspecified</c> gender applies only to players, every
/// player stored with <c>mixed</c> moves to <c>unspecified</c>, a gender an administrator added keeps both scopes, and
/// existing registrations are not flagged for gender review.
/// </summary>
[Collection(PostgreSqlCollection.Name)]
public sealed class GenderScopesMigrationTests(PostgreSqlFixture fixture)
{
    private const string PreviousMigration = "20261223185329_AddRegistrationClosingAndSeedRanks";
    private static readonly Guid Female = Guid.Parse("a1000000-0000-0000-0000-000000000002");
    private static readonly Guid Mixed = Guid.Parse("a1000000-0000-0000-0000-000000000003");
    private static readonly Guid Unspecified = Guid.Parse("a1000000-0000-0000-0000-000000000004");

    [Fact]
    public async Task Migrate_ExistingRows_ScopeTheGenders_AndMoveMixedPlayersToUnspecified()
    {
        var connectionString = await fixture.CreateEmptyDatabaseAsync();
        var (organization, tournament, registration) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        var (mixedPlayer, femalePlayer, noGenderPlayer, customGender) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        await using (var before = PostgreSqlFixture.CreateContext(connectionString))
        {
            await before.GetService<IMigrator>().MigrateAsync(PreviousMigration);
            await before.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO genders (id, name, key, is_active, sort_order, created_at_utc, updated_at_utc)
                VALUES ({customGender}, 'Otro', 'other', true, 9, now(), now());
                INSERT INTO organizations (id, tenant_id, display_name, type, is_active, created_by_user_id, created_at_utc, updated_at_utc, public_profile_enabled)
                VALUES ({organization}, {Guid.NewGuid()}, 'Org', 'club', true, {Guid.NewGuid()}, now(), now(), false);
                INSERT INTO players (id, organization_id, first_name, last_name, gender_id, is_active, created_at_utc, updated_at_utc)
                VALUES ({mixedPlayer}, {organization}, 'Ana', 'Gil', {Mixed}, true, now(), now()),
                       ({femalePlayer}, {organization}, 'Bea', 'Paz', {Female}, true, now(), now()),
                       ({noGenderPlayer}, {organization}, 'Eva', 'Sol', NULL, true, now(), now());
                INSERT INTO tournaments (id, organization_id, sport_id, name, gender_id, start_date, end_date, is_active, created_at_utc, updated_at_utc, selected_court_ids, is_public)
                VALUES ({tournament}, {organization}, {TestRows.PadelSportId}, 'Open', {Mixed}, DATE '2027-01-10', DATE '2027-01-12', true, now(), now(), '[]', false);
                INSERT INTO tournament_registrations (id, tournament_id, organization_id, status, source, payment_status, public_name_consent, is_active, revision, created_at_utc, updated_at_utc)
                VALUES ({registration}, {tournament}, {organization}, 'pending', 'admin', 'notRequired', false, true, 0, now(), now());
                """);
        }

        await using var after = PostgreSqlFixture.CreateContext(connectionString);
        await after.Database.MigrateAsync();

        var genders = await after.Genders.AsNoTracking().OrderBy(g => g.SortOrder).ToListAsync();
        Assert.Equal(
            [("male", true, true), ("female", true, true), ("mixed", false, true), ("unspecified", true, false), ("other", true, true)],
            genders.Select(g => (g.Key, g.AppliesToPlayers, g.AppliesToTournaments)));
        Assert.Equal(("Sin definir", 4), genders.Where(g => g.Id == Unspecified).Select(g => (g.Name, g.SortOrder)).Single());
        var players = await after.Players.AsNoTracking().ToDictionaryAsync(p => p.Id, p => p.GenderId);
        Assert.Equal((Unspecified, Female, (Guid?)null), (players[mixedPlayer], players[femalePlayer], players[noGenderPlayer]));
        Assert.Equal(Mixed, await after.Tournaments.AsNoTracking().Where(t => t.Id == tournament).Select(t => t.GenderId).SingleAsync());
        Assert.False(await after.TournamentRegistrations.AsNoTracking().Where(r => r.Id == registration).Select(r => r.RequiresGenderReview).SingleAsync());
        Assert.Empty(await after.Database.GetPendingMigrationsAsync());
    }
}
