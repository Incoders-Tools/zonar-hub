using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Npgsql;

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

        options.UseNpgsql(WithDefaults(connectionString), npgsql =>
            npgsql.MigrationsAssembly(typeof(ZonarHubDbContext).Assembly.GetName().Name));
    }

    /// <summary>
    /// The connection string with GSS encryption disabled unless it sets the mode itself. By default Npgsql first
    /// tries GSS encryption, which loads the native Kerberos library (<c>libgssapi_krb5.so.2</c>); the runtime image
    /// does not ship it, so every first connection logged a load error. The database does not use Kerberos.
    /// </summary>
    internal static string WithDefaults(string connectionString)
    {
        DbConnectionStringBuilder configured;
        NpgsqlConnectionStringBuilder builder;
        try
        {
            configured = new DbConnectionStringBuilder { ConnectionString = connectionString };
            builder = new NpgsqlConnectionStringBuilder(connectionString);
        }
        catch (ArgumentException)
        {
            // Left as configured: Npgsql reports the malformed string when the context connects.
            return connectionString;
        }

        // NpgsqlConnectionStringBuilder.ContainsKey answers whether a keyword exists, not whether it is set.
        if (configured.Keys.Cast<string>().Any(IsGssEncryptionModeKeyword))
        {
            return connectionString;
        }

        builder.GssEncryptionMode = GssEncryptionMode.Disable;
        return builder.ConnectionString;
    }

    // Npgsql matches keywords ignoring case and spaces: "GSS Encryption Mode" and "GssEncryptionMode" are one setting.
    private static bool IsGssEncryptionModeKeyword(string keyword) =>
        keyword.Replace(" ", string.Empty, StringComparison.Ordinal)
            .Equals(nameof(NpgsqlConnectionStringBuilder.GssEncryptionMode), StringComparison.OrdinalIgnoreCase);
}
