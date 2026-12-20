using Microsoft.EntityFrameworkCore;

namespace ZonarHub.Infrastructure.Persistence.Relational.PostgreSql;

/// <summary>
/// PostgreSQL through Npgsql, with the migrations in <c>Migrations/PostgreSql</c>.
/// </summary>
internal sealed class PostgreSqlProvider : IRelationalProvider
{
    public string Name => PersistenceOptions.PostgreSqlProvider;

    public IDatabaseErrorClassifier ErrorClassifier { get; } = new NpgsqlDatabaseErrorClassifier();

    public void Configure(DbContextOptionsBuilder options, string connectionString)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

        options.UseNpgsql(connectionString, npgsql =>
            npgsql.MigrationsAssembly(typeof(ZonarHubDbContext).Assembly.GetName().Name));
    }
}
