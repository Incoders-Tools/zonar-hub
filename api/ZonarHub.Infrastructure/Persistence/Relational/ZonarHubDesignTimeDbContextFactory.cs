using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using ZonarHub.Infrastructure.Persistence.Relational.PostgreSql;

namespace ZonarHub.Infrastructure.Persistence.Relational;

/// <summary>
/// Builds the context for <c>dotnet ef</c> (generating PostgreSQL migrations). Generation never connects;
/// commands that do (<c>database update</c>) read <c>ConnectionStrings__ZonarHub</c> from the environment.
/// </summary>
internal sealed class ZonarHubDesignTimeDbContextFactory : IDesignTimeDbContextFactory<ZonarHubDbContext>
{
    internal const string ConnectionStringVariable = "ConnectionStrings__" + RelationalPersistenceExtensions.ConnectionStringName;

    internal const string LocalConnectionString =
        "Host=localhost;Port=5432;Database=zonarhub;Username=postgres;Password=postgres";

    public ZonarHubDbContext CreateDbContext(string[] args) => Create(Environment.GetEnvironmentVariable);

    internal static ZonarHubDbContext Create(Func<string, string?> getVariable)
    {
        var connectionString = getVariable(ConnectionStringVariable);
        var options = new DbContextOptionsBuilder<ZonarHubDbContext>();
        new PostgreSqlProvider().Configure(
            options,
            string.IsNullOrWhiteSpace(connectionString) ? LocalConnectionString : connectionString);

        return new ZonarHubDbContext(options.Options);
    }
}
