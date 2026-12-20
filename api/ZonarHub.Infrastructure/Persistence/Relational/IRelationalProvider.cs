using Microsoft.EntityFrameworkCore;

namespace ZonarHub.Infrastructure.Persistence.Relational;

/// <summary>
/// One database engine behind <see cref="ZonarHubDbContext"/>. Adding an engine means adding one
/// implementation, generating that engine's migrations and selecting it with <c>Persistence:Provider</c>.
/// </summary>
public interface IRelationalProvider
{
    /// <summary>
    /// The <c>Persistence:Provider</c> value that selects this engine.
    /// </summary>
    string Name { get; }

    /// <summary>
    /// Maps this engine's errors to <see cref="DatabaseError"/>.
    /// </summary>
    IDatabaseErrorClassifier ErrorClassifier { get; }

    /// <summary>
    /// Points the context options at this engine and its migrations.
    /// </summary>
    void Configure(DbContextOptionsBuilder options, string connectionString);
}
