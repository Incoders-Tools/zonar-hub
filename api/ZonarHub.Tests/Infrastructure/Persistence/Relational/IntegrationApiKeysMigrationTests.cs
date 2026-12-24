using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace ZonarHub.Tests.Infrastructure.Persistence.Relational;

/// <summary>
/// Migration <c>AddIntegrationApiKeys</c> on a database that already holds a recorded result: the result keeps its
/// score and has no origin, and the API key and idempotency tables start empty with their unique indexes.
/// </summary>
[Collection(PostgreSqlCollection.Name)]
public sealed class IntegrationApiKeysMigrationTests(PostgreSqlFixture fixture)
{
    private const string PreviousMigration = "20261224024632_AddGenderScopesAndRegistrationGenderReview";

    [Fact]
    public async Task Migrate_ExistingResult_KeepsItsScoreWithoutOrigin()
    {
        var connectionString = await fixture.CreateEmptyDatabaseAsync();
        var (organization, tournament, draw) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        const string empty = "{}";
        await using (var before = PostgreSqlFixture.CreateContext(connectionString))
        {
            await before.GetService<IMigrator>().MigrateAsync(PreviousMigration);
            await before.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO organizations (id, tenant_id, display_name, type, is_active, created_by_user_id, created_at_utc, updated_at_utc, public_profile_enabled)
                VALUES ({organization}, {Guid.NewGuid()}, 'Org', 'club', true, {Guid.NewGuid()}, now(), now(), false);
                INSERT INTO tournaments (id, organization_id, sport_id, name, start_date, end_date, is_active, created_at_utc, updated_at_utc, selected_court_ids, is_public, registrations_closed)
                VALUES ({tournament}, {organization}, {TestRows.PadelSportId}, 'Open', DATE '2027-01-10', DATE '2027-01-12', true, now(), now(), '[]', false, false);
                INSERT INTO tournament_draws (id, tournament_id, organization_id, status, format, participation_format, randomization_mode, seed, options, request, structure, created_at_utc, updated_at_utc, revision)
                VALUES ({draw}, {tournament}, {organization}, 'draft', 'singleElimination', 'pair', 'seeded', '7', {empty}, {empty}, {empty}, now(), now(), 0);
                INSERT INTO tournament_draw_match_results (draw_id, match_id, status, sets, created_at_utc, updated_at_utc)
                VALUES ({draw}, 'KO-R1-M1', 'completed', '[]', now(), now());
                """);
        }

        await using var after = PostgreSqlFixture.CreateContext(connectionString);
        await after.Database.MigrateAsync();

        var result = await after.TournamentDrawMatchResults.AsNoTracking().SingleAsync(r => r.DrawId == draw);
        Assert.Equal("completed", result.Status);
        Assert.Equal(((string?)null, (Guid?)null, (Guid?)null, (string?)null, (string?)null),
            (result.OriginChannel, result.OriginUserId, result.OriginApiKeyId, result.OriginReference, result.OriginReportedBy));
        Assert.Empty(await after.OrganizationApiKeys.ToListAsync());
        Assert.Empty(await after.IntegrationIdempotencyRecords.ToListAsync());
        Assert.Empty(await after.Database.GetPendingMigrationsAsync());
        var uniqueIndexes = await after.Database
            .SqlQueryRaw<string>("SELECT indexname AS \"Value\" FROM pg_indexes WHERE schemaname = 'public' AND indexdef LIKE 'CREATE UNIQUE INDEX%' AND indexname LIKE 'ux_organization_api_keys_%' AND tablename = 'organization_api_keys'")
            .ToListAsync();
        Assert.Equal(["ux_organization_api_keys_organization_active_name", "ux_organization_api_keys_prefix"], uniqueIndexes.Order(StringComparer.Ordinal));
    }
}
