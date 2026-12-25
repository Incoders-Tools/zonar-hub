using Npgsql;
using ZonarHub.Infrastructure.Persistence.Relational.PostgreSql;
using ZonarHub.Tests.Infrastructure.Persistence.Relational;

namespace ZonarHub.Tests.Infrastructure.DemoData;

/// <summary>
/// The databases of one demo data test, reached with connection pooling on; <see cref="ClearPoolsAsync"/> closes their
/// idle connections when the test ends.
/// </summary>
/// <remarks>
/// <see cref="PostgreSqlFixture"/> turns pooling off so no idle connection keeps its template busy while it is cloned.
/// A demo run sends over a thousand queries (a fresh <c>multisport</c> run about 1,300), and without pooling each one
/// opens a TCP connection whose local port then waits up to two minutes (TIME_WAIT) before it can be reused. A few such
/// runs in a row exhaust the Windows dynamic port range (16,384 ports): a connection fails with "Only one usage of each
/// socket address (protocol/network address/port) is normally permitted" (10048), which a demo step reports as its
/// failure, so tests failed at random. These databases are never cloned, so their connections can be pooled.
/// </remarks>
internal sealed class DemoDatabases(PostgreSqlFixture fixture)
{
    private readonly List<string> _created = [];

    /// <summary>A new database without any table (see <see cref="PostgreSqlFixture.CreateEmptyDatabaseAsync"/>), pooled.</summary>
    public async Task<string> CreateEmptyAsync()
    {
        var database = Pooled(await fixture.CreateEmptyDatabaseAsync());
        _created.Add(database);
        return database;
    }

    /// <summary>Closes the idle pooled connections of every database this test created.</summary>
    public Task ClearPoolsAsync()
    {
        // A pool is keyed by its exact connection string: the provider's (what EF Core opens) and the plain one.
        foreach (var database in _created)
        {
            foreach (var connectionString in new[] { database, PostgreSqlProvider.WithDefaults(database) }.Distinct(StringComparer.Ordinal))
            {
                using var connection = new NpgsqlConnection(connectionString);
                NpgsqlConnection.ClearPool(connection);
            }
        }

        return Task.CompletedTask;
    }

    private static string Pooled(string connectionString) =>
        new NpgsqlConnectionStringBuilder(connectionString) { Pooling = true }.ConnectionString;
}
