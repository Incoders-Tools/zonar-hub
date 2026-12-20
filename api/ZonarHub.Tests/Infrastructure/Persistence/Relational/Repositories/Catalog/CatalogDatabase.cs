using Npgsql;
using ZonarHub.Infrastructure.Persistence.Relational;
using ZonarHub.Infrastructure.Persistence.Relational.PostgreSql;

namespace ZonarHub.Tests.Infrastructure.Persistence.Relational.Repositories.Catalog;

/// <summary>
/// Contexts over the migrated database of one catalog repository test class. The classes share their database
/// across tests, so every test writes rows with unique keys and asserts only on its own rows or on the seeds.
/// </summary>
internal static class CatalogDatabase
{
    internal static readonly DateTime Created = new(2026, 12, 1, 9, 30, 15, DateTimeKind.Utc);
    internal static readonly DateTime Updated = new(2026, 12, 2, 18, 45, 30, DateTimeKind.Utc);
    internal static readonly DateTime Now = new(2026, 12, 20, 10, 0, 0, DateTimeKind.Utc);

    internal static readonly NpgsqlDatabaseErrorClassifier Classifier = new();

    internal static async Task<ZonarHubDbContext> OpenAsync(PostgreSqlFixture fixture, Type testClass) =>
        PostgreSqlFixture.CreateContext(await fixture.DatabaseForAsync(testClass));

    /// <summary>
    /// A context whose database does not exist, so every command fails with a provider error.
    /// </summary>
    internal static async Task<ZonarHubDbContext> OpenMissingDatabaseAsync(PostgreSqlFixture fixture, Type testClass)
    {
        var connectionString = new NpgsqlConnectionStringBuilder(await fixture.DatabaseForAsync(testClass))
        {
            Database = "zonarhub_missing_" + Guid.NewGuid().ToString("N"),
        }.ConnectionString;

        return PostgreSqlFixture.CreateContext(connectionString);
    }

    /// <summary>
    /// A short unique lowercase token for keys and names.
    /// </summary>
    internal static string Token() => Guid.NewGuid().ToString("N")[..12];

    internal static void AssertUniqueViolation(Exception exception, string constraintName)
    {
        var error = Classifier.Classify(exception);
        Assert.Equal(DatabaseErrorKind.UniqueViolation, error.Kind);
        Assert.Equal(constraintName, error.ConstraintName);
    }
}
