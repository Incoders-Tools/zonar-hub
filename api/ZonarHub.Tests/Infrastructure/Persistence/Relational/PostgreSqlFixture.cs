using System.Collections.Concurrent;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Testcontainers.PostgreSql;
using ZonarHub.Infrastructure.Persistence.Relational;
using ZonarHub.Infrastructure.Persistence.Relational.PostgreSql;

namespace ZonarHub.Tests.Infrastructure.Persistence.Relational;

[CollectionDefinition(Name)]
public sealed class PostgreSqlCollection : ICollectionFixture<PostgreSqlFixture>
{
    public const string Name = "PostgreSql";
}

/// <summary>
/// One PostgreSQL container per test run. The migrations are applied once to a template database; each test
/// class gets its own database cloned from the template, so classes never see each other's rows.
/// </summary>
public sealed class PostgreSqlFixture : IAsyncLifetime
{
    private const string TemplateDatabase = "zonarhub_template";

    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:17-alpine").Build();

    private readonly ConcurrentDictionary<Type, Lazy<Task<string>>> _classDatabases = new();
    private readonly SemaphoreSlim _createLock = new(1, 1);

    public async Task InitializeAsync()
    {
        await _container.StartAsync();
        await ExecuteAsync($"CREATE DATABASE {TemplateDatabase}");

        await using var context = CreateContext(ConnectionStringFor(TemplateDatabase));
        await context.Database.MigrateAsync();
    }

    public async Task DisposeAsync()
    {
        _createLock.Dispose();
        await _container.DisposeAsync();
    }

    /// <summary>
    /// The migrated database of a test class, cloned from the template on first use.
    /// </summary>
    public Task<string> DatabaseForAsync(Type testClass) =>
        _classDatabases.GetOrAdd(testClass, _ => new Lazy<Task<string>>(() => CreateDatabaseAsync($"TEMPLATE {TemplateDatabase}"))).Value;

    /// <summary>
    /// A new database without any table, for tests that apply the migrations themselves.
    /// </summary>
    public Task<string> CreateEmptyDatabaseAsync() => CreateDatabaseAsync("TEMPLATE template0");

    public static ZonarHubDbContext CreateContext(string connectionString)
    {
        var options = new DbContextOptionsBuilder<ZonarHubDbContext>();
        new PostgreSqlProvider().Configure(options, connectionString);

        return new ZonarHubDbContext(options.Options);
    }

    // Pooling is off so no idle connection keeps the template busy while it is cloned.
    private string ConnectionStringFor(string database) =>
        new NpgsqlConnectionStringBuilder(_container.GetConnectionString())
        {
            Database = database,
            Pooling = false,
        }.ConnectionString;

    private async Task<string> CreateDatabaseAsync(string template)
    {
        var name = "zonarhub_" + Guid.NewGuid().ToString("N");

        await _createLock.WaitAsync();
        try
        {
            await ExecuteAsync($"CREATE DATABASE {name} {template}");
        }
        finally
        {
            _createLock.Release();
        }

        return ConnectionStringFor(name);
    }

    private async Task ExecuteAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(ConnectionStringFor("postgres"));
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }
}
