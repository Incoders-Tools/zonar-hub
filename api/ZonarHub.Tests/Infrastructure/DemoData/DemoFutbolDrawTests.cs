using Microsoft.EntityFrameworkCore;
using Npgsql;
using ZonarHub.Tests.Infrastructure.Persistence.Relational;
using static ZonarHub.Tests.Infrastructure.DemoData.DemoDataPacksTests;

namespace ZonarHub.Tests.Infrastructure.DemoData;

/// <summary>
/// How the futbol draw step of the demo packs fails, and the connections a demo pack run opens (the cause of the random
/// failures of these tests), against a real PostgreSQL database.
/// </summary>
[Collection(PostgreSqlCollection.Name)]
public sealed class DemoFutbolDrawTests(PostgreSqlFixture fixture) : IAsyncLifetime
{
    private readonly DemoDatabases _databases = new(fixture);

    public Task InitializeAsync() => Task.CompletedTask;

    public Task DisposeAsync() => _databases.ClearPoolsAsync();

    [Fact]
    public async Task Run_WhenTheDatabaseRefusesAResult_ReportsTheDatabaseReason_WithoutFailingTheMigration()
    {
        var db = await MigratedWithAdminAsync(_databases);
        await AddTournamentAsync(db);
        await using (var context = PostgreSqlFixture.CreateContext(db))
        {
            // EF Core wraps the database error in "see the inner exception": the line must still say why.
            await context.Database.ExecuteSqlRawAsync("""
                CREATE FUNCTION refuse_demo_result() RETURNS trigger LANGUAGE plpgsql AS
                $$ BEGIN RAISE EXCEPTION 'demo results are refused'; END $$;
                CREATE TRIGGER refuse_demo_result BEFORE INSERT ON tournament_draw_match_results
                FOR EACH ROW EXECUTE FUNCTION refuse_demo_result();
                """);
        }

        var (exitCode, output, error) = await RunAsync(DemoDataPacksTests.Configuration(db, Slug, "multisport"));

        Assert.Equal(
            "Demo data pack 'multisport' from DemoData:Packs failed: " +
            "An error occurred while saving the entity changes. See the inner exception for details. ---> " +
            "P0001: demo results are refused",
            error);
        Assert.Equal((0, Lines(Migrated, AdminExists, PadelSeeded, MultisportSeeded)), (exitCode, output));
        await using var check = PostgreSqlFixture.CreateContext(db);
        Assert.False(await check.TournamentDrawMatchResults.AnyAsync());
    }

    [Fact]
    public async Task Run_WithTheMultisportPack_OpensAFewDatabaseSessions_NotOnePerQuery()
    {
        var db = await MigratedWithAdminAsync(_databases);
        await AddTournamentAsync(db);
        var before = await SessionsAsync(db);

        var result = await RunAsync(DemoDataPacksTests.Configuration(db, Slug, "multisport"));

        Assert.Equal((0, Lines(Migrated, AdminExists, PadelSeeded, MultisportSeeded, FutbolDrawn("multisport")), ""), result);
        // Unpooled, this run opened about 1,300 sessions, one per query: enough TIME_WAIT ports to exhaust the range.
        var opened = await SessionsAsync(db) - before;
        Assert.InRange(opened, 1, 50);
    }

    /// <summary>The sessions ever opened to the database, as its statistics count them (this reading included).</summary>
    private static async Task<long> SessionsAsync(string db)
    {
        // A backend reports its statistics when it goes idle; give the last ones a moment.
        await Task.Delay(TimeSpan.FromSeconds(2));
        await using var connection = new NpgsqlConnection(new NpgsqlConnectionStringBuilder(db) { Pooling = false }.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            "SELECT sessions FROM pg_stat_database WHERE datname = current_database()", connection);
        return (long)(await command.ExecuteScalarAsync())!;
    }
}
