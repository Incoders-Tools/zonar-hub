using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using ZonarHub.Infrastructure.Persistence.Relational;

namespace ZonarHub.Tests.Infrastructure.Persistence.Relational;

/// <summary>
/// The same model on engines other than PostgreSQL: nothing in it may depend on PostgreSQL-only features.
/// </summary>
public sealed class ProviderPortabilityTests
{
    [Fact]
    public void SqlServer_GeneratesACreateScriptWithEveryTableAndCatalogSeed()
    {
        var options = new DbContextOptionsBuilder<ZonarHubDbContext>()
            .UseSqlServer("Server=localhost;Database=zonarhub;Integrated Security=true;TrustServerCertificate=true")
            .Options;
        using var context = new ZonarHubDbContext(options);

        var script = context.Database.GenerateCreateScript();

        Assert.All(context.Model.GetEntityTypes(), entity =>
            Assert.Contains($"CREATE TABLE [{entity.GetTableName()}] (", script, StringComparison.Ordinal));
        Assert.All(
            ["sports", "genders", "categories", "tournament_modalities", "tournament_statuses", "tournament_rules", "roles",
                "system_modules", "system_tools", "email_templates"],
            table => Assert.Contains($"INSERT INTO [{table}] (", script, StringComparison.Ordinal));

        // SQL Server allows one NULL per unique index, so EF filters nullable unique indexes; PostgreSQL needs no filter.
        Assert.Contains(
            "CREATE UNIQUE INDEX [ux_users_phone] ON [users] ([phone]) WHERE [phone] IS NOT NULL;",
            script,
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task Sqlite_CreatesTheSchemaInMemory_AndReadsTheSeedsBack()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<ZonarHubDbContext>().UseSqlite(connection).Options;
        await using var context = new ZonarHubDbContext(options);

        Assert.True(await context.Database.EnsureCreatedAsync());

        Assert.Equal(5, await context.Sports.CountAsync());
        Assert.Equal(7, await context.EmailTemplates.CountAsync());
        Assert.Equal(3, await context.TournamentModalities.CountAsync());
        Assert.Equal(4, await context.Genders.CountAsync());
        Assert.Equal(8, await context.Categories.CountAsync());
        Assert.Equal(6, await context.Roles.CountAsync());
        Assert.Equal(4, await context.SystemModules.CountAsync());
        Assert.Equal(26, await context.SystemTools.CountAsync());
        Assert.Equal(4, await context.TournamentStatuses.CountAsync());
        Assert.Equal(3, await context.TournamentRules.CountAsync());

        var padel = await context.Sports.SingleAsync(s => s.Key == "padel");
        Assert.Equal(("Padel", "padel", "svg"), (padel.Name, padel.Icon, padel.IconSource));
        Assert.Equal(
            [Guid.Parse("550e8400-e29b-41d4-a716-446655440002"), Guid.Parse("550e8400-e29b-41d4-a716-446655440001")],
            padel.ModalityIds);
        Assert.Equal("1ª Categoría", (await context.Categories.SingleAsync(c => c.Key == "first")).Name);
    }
}
