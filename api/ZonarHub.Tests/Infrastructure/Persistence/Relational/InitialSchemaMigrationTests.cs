using Microsoft.EntityFrameworkCore;
using ZonarHub.Infrastructure.Persistence.Relational;

namespace ZonarHub.Tests.Infrastructure.Persistence.Relational;

[Collection(PostgreSqlCollection.Name)]
public sealed class InitialSchemaMigrationTests(PostgreSqlFixture fixture)
{
    private static readonly DateTime SeededAtUtc = new(2026, 12, 19, 0, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task Migrate_AppliesTheInitialSchema_AndLeavesNothingPending()
    {
        await using var context = await CreateContextAsync();

        var applied = await context.Database.GetAppliedMigrationsAsync();
        var pending = await context.Database.GetPendingMigrationsAsync();

        Assert.Single(applied, id => id.EndsWith("_InitialSchema", StringComparison.Ordinal));
        Assert.Empty(pending);
    }

    [Fact]
    public async Task Model_HasNoChangesMissingFromTheMigrations()
    {
        await using var context = await CreateContextAsync();

        Assert.False(context.Database.HasPendingModelChanges());
    }

    [Fact]
    public async Task Migrate_CreatesExactlyTheModelTables()
    {
        await using var context = await CreateContextAsync();
        var modelTables = context.Model.GetEntityTypes().Select(e => e.GetTableName()!).Order(StringComparer.Ordinal);

        var databaseTables = await context.Database
            .SqlQueryRaw<string>(
                "SELECT table_name AS \"Value\" FROM information_schema.tables "
                + "WHERE table_schema = 'public' AND table_name <> '__EFMigrationsHistory'")
            .ToListAsync();

        Assert.Equal(modelTables, databaseTables.Order(StringComparer.Ordinal));
        Assert.Equal(37, databaseTables.Count);
        Assert.DoesNotContain("registrations", databaseTables);
    }

    [Theory]
    [InlineData("ux_players_organization_email")]
    [InlineData("ux_players_organization_document")]
    [InlineData("ux_players_organization_user")]
    [InlineData("ux_tournaments_public_slug")]
    [InlineData("ux_tournaments_org_key")]
    [InlineData("ix_complexes_key_org")]
    [InlineData("ux_users_email")]
    [InlineData("ux_users_phone")]
    [InlineData("ux_tenants_key")]
    [InlineData("ux_tenants_contact_email")]
    [InlineData("ux_roles_name")]
    [InlineData("ux_email_templates_key")]
    [InlineData("ux_tournament_draws_tournament")]
    [InlineData("ux_system_settings_scope_key_owner")]
    [InlineData("ux_tournament_eligibility_profiles_organization_name")]
    [InlineData("ux_tournament_registration_participants_active_player")]
    [InlineData("ux_tournament_registration_participants_player")]
    [InlineData("sports_key_key")]
    [InlineData("ux_teams_organization_sport_name")]
    public async Task Migrate_KeepsTheUniqueIndexNamesTheApiMapsConflictsBy(string indexName)
    {
        await using var context = await CreateContextAsync();

        var definition = await context.Database
            .SqlQuery<string>($"SELECT indexdef AS \"Value\" FROM pg_indexes WHERE schemaname = 'public' AND indexname = {indexName}")
            .SingleAsync();

        Assert.StartsWith($"CREATE UNIQUE INDEX {indexName} ON public.", definition, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("fk_tournaments_eligibility_profile", "tournaments", "RESTRICT")]
    [InlineData("fk_tournament_registrations_team", "tournament_registrations", "SET NULL")]
    [InlineData("fk_team_members_team", "team_members", "CASCADE")]
    [InlineData("fk_tournament_registration_participants_registration", "tournament_registration_participants", "CASCADE")]
    [InlineData("fk_user_org_permissions_tool", "user_organization_permissions", "CASCADE")]
    [InlineData("fk_users_tenant", "users", "SET NULL")]
    [InlineData("impersonation_audit_session_id_fkey", "impersonation_audit", "NO ACTION")]
    public async Task Migrate_KeepsTheForeignKeyNamesAndDeleteRules(string constraintName, string table, string deleteRule)
    {
        await using var context = await CreateContextAsync();

        var rule = await context.Database
            .SqlQuery<string>(
                $"""
                SELECT r.delete_rule AS "Value"
                FROM information_schema.referential_constraints r
                JOIN information_schema.table_constraints t ON t.constraint_name = r.constraint_name
                WHERE r.constraint_name = {constraintName} AND t.table_name = {table}
                """)
            .SingleAsync();

        Assert.Equal(deleteRule, rule);
    }

    [Fact]
    public async Task Seeds_ReadBackTheFinalCatalogs()
    {
        await using var context = await CreateContextAsync();

        Assert.Equal(
            ["padel", "tenis", "futbol", "rugby", "pickleball"],
            await context.Sports.OrderBy(s => s.SortOrder).Select(s => s.Key).ToListAsync());
        var padel = await context.Sports.SingleAsync(s => s.Key == "padel");
        Assert.Equal(("padel", "svg"), (padel.Icon, padel.IconSource));
        Assert.Equal(
            [("padel", "sets"), ("tenis", "sets"), ("futbol", "goals"), ("rugby", "goals"), ("pickleball", "sets")],
            (await context.Sports.OrderBy(s => s.SortOrder).ToListAsync()).Select(s => (s.Key, s.ScoringKind)));

        Assert.Equal(
            ["auth.change_email", "auth.invite_user", "auth.magic_link", "auth.password_reset", "auth.reauthentication",
                "auth.verification_code", "auth.welcome"],
            await context.EmailTemplates.OrderBy(t => t.Key).Select(t => t.Key).ToListAsync());
        Assert.Equal(
            ["single", "doubles", "teams"],
            await context.TournamentModalities.OrderBy(m => m.SortOrder).Select(m => m.Key).ToListAsync());
        Assert.Equal(
            [("male", "Caballeros", true, true), ("female", "Damas", true, true), ("mixed", "Mixto", false, true), ("unspecified", "Sin definir", true, false)],
            (await context.Genders.OrderBy(g => g.SortOrder).ToListAsync()).Select(g => (g.Key, g.Name, g.AppliesToPlayers, g.AppliesToTournaments)));
        Assert.Equal(
            ["first", "second", "third", "fourth", "fifth", "sixth", "seventh", "promotional"],
            await context.Categories.OrderBy(c => c.SortOrder).Select(c => c.Key).ToListAsync());
        Assert.Equal(
            ["promotional"],
            await context.Categories.Where(c => !c.IsActive).Select(c => c.Key).ToListAsync());
        Assert.Equal(
            ["system_admin", "admin", "viewer", "editor", "user", "player"],
            await context.Roles.OrderBy(r => r.Id).Select(r => r.Name).ToListAsync());
        Assert.Equal(
            ["dashboard", "circuit", "catalog", "system"],
            await context.SystemModules.OrderBy(m => m.SortOrder).Select(m => m.Key).ToListAsync());
        Assert.Equal(
            ["registration_open", "in_progress", "finished", "cancelled"],
            await context.TournamentStatuses.OrderBy(s => s.SortOrder).Select(s => s.Key).ToListAsync());
        Assert.Equal(
            ["Best of 3 + super tie-break", "Pro Set 9 games", "Round Robin + Knockout"],
            await context.TournamentRules.OrderBy(r => r.SortOrder).Select(r => r.Name).ToListAsync());
    }

    [Fact]
    public async Task Seeds_LinkEverySportToItsModalities_PrimaryModalityFirst()
    {
        await using var context = await CreateContextAsync();

        var modalityKeys = await context.TournamentModalities.ToDictionaryAsync(m => m.Id, m => m.Key);
        var sports = await context.Sports.OrderBy(s => s.SortOrder).ToListAsync();

        Assert.Equal(
            [
                ("padel", "doubles,single"),
                ("tenis", "single,doubles"),
                ("futbol", "teams"),
                ("rugby", "teams"),
                ("pickleball", "doubles,single"),
            ],
            sports.Select(s => (s.Key, string.Join(',', s.ModalityIds.Select(id => modalityKeys[id])))));
    }

    [Fact]
    public async Task Seeds_NameTheDefaultRuleSetsInEverySupportedLocale()
    {
        await using var context = await CreateContextAsync();

        var rules = await context.TournamentRules.OrderBy(r => r.SortOrder).ToListAsync();

        Assert.Equal(
            [
                ("Al mejor de 3 + super tie-break", "Best of 3 + super tie-break", "Melhor de 3 + super tie-break"),
                ("Pro set a 9 juegos", "Pro Set 9 games", "Pro set de 9 games"),
                ("Fase de grupos + eliminatoria", "Round Robin + Knockout", "Fase de grupos + eliminatória"),
            ],
            rules.Select(r => (r.NameEs, r.NameEn, r.NamePt)));
    }

    [Fact]
    public async Task Seeds_ReadBackThePermissionCatalogAfterEveryDataMigration()
    {
        await using var context = await CreateContextAsync();

        var tools = await context.SystemTools.ToListAsync();

        Assert.Equal(26, tools.Count);
        Assert.DoesNotContain(tools, t => t.Key == "tenants");
        Assert.Equal(
            ["actions", "app-logs", "audit", "email-templates", "plans", "roles", "security", "tournament-modalities"],
            tools.Where(t => t.IsSystemAdminOnly).Select(t => t.Key).Order(StringComparer.Ordinal));
        Assert.Equal(
            [("module_catalog", 7), ("module_circuit", 7), ("module_dashboard", 1), ("module_system", 11)],
            tools.GroupBy(t => t.ModuleId).Select(g => (g.Key, g.Count())).OrderBy(g => g.Key, StringComparer.Ordinal));
    }

    [Fact]
    public async Task Seeds_CarryTheFixedSeedTimestamp()
    {
        await using var context = await CreateContextAsync();

        var timestamps = new List<DateTime>();
        timestamps.AddRange(await context.Sports.Select(r => r.CreatedAtUtc).ToListAsync());
        timestamps.AddRange(await context.EmailTemplates.Select(r => r.UpdatedAtUtc).ToListAsync());
        timestamps.AddRange(await context.Roles.Select(r => r.CreatedAtUtc).ToListAsync());
        timestamps.AddRange(await context.SystemTools.Select(r => r.UpdatedAtUtc).ToListAsync());

        Assert.All(timestamps, t => Assert.Equal(SeededAtUtc, t));
        Assert.All(timestamps, t => Assert.Equal(DateTimeKind.Utc, t.Kind));
    }

    private async Task<ZonarHubDbContext> CreateContextAsync() =>
        PostgreSqlFixture.CreateContext(await fixture.DatabaseForAsync(GetType()));
}
