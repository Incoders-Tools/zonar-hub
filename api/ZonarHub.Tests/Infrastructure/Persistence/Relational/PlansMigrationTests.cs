using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using ZonarHub.Domain.Plans;

namespace ZonarHub.Tests.Infrastructure.Persistence.Relational;

/// <summary>
/// Migration <c>AddPlans</c> on a database that already holds organizations: the <c>plans</c> catalog is created with the
/// initial plan, every existing organization is assigned to it, and <c>organizations.plan_id</c> is then required and a
/// foreign key to <c>plans</c>.
/// </summary>
[Collection(PostgreSqlCollection.Name)]
public sealed class PlansMigrationTests(PostgreSqlFixture fixture)
{
    private const string PreviousMigration = "20261225075544_AddGoalScoring";

    [Fact]
    public async Task Migrate_ExistingOrganizations_GetTheInitialPlan_AndThePlanBecomesARequiredForeignKey()
    {
        var connectionString = await fixture.CreateEmptyDatabaseAsync();
        var (first, second) = (Guid.NewGuid(), Guid.NewGuid());
        await using (var before = PostgreSqlFixture.CreateContext(connectionString))
        {
            await before.GetService<IMigrator>().MigrateAsync(PreviousMigration);
            await before.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO organizations (id, tenant_id, display_name, type, is_active, created_by_user_id, created_at_utc, updated_at_utc, public_profile_enabled)
                VALUES ({first}, {Guid.NewGuid()}, 'Org A', 'club', true, {Guid.NewGuid()}, now(), now(), false),
                       ({second}, {Guid.NewGuid()}, 'Org B', 'estandar', false, {Guid.NewGuid()}, now(), now(), false);
                """);
        }

        await using var after = PostgreSqlFixture.CreateContext(connectionString);
        await after.Database.MigrateAsync();

        Assert.Empty(await after.Database.GetPendingMigrationsAsync());
        var migrations = after.Database.GetMigrations().ToList();
        Assert.EndsWith("_AddPlans", migrations[migrations.IndexOf(PreviousMigration) + 1], StringComparison.Ordinal);

        var plan = await after.Plans.AsNoTracking().SingleAsync();
        Assert.Equal(
            (Plan.InitialId.Value, "initial", "Inicial", (int?)1),
            (plan.Id, plan.Key, plan.Name, plan.MaxTournamentsPerMonth));
        Assert.Equal(
            [(first, Plan.InitialId.Value), (second, Plan.InitialId.Value)],
            (await after.Organizations.AsNoTracking().OrderBy(o => o.DisplayName).ToListAsync()).Select(o => (o.Id, o.PlanId)));

        var missingPlan = await Assert.ThrowsAsync<PostgresException>(() => after.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE organizations SET plan_id = {Guid.NewGuid()} WHERE id = {first}"));
        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, missingPlan.SqlState);
        var nullPlan = await Assert.ThrowsAsync<PostgresException>(() => after.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE organizations SET plan_id = NULL WHERE id = {first}"));
        Assert.Equal(PostgresErrorCodes.NotNullViolation, nullPlan.SqlState);
    }
}
