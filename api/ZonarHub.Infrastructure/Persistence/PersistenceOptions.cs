namespace ZonarHub.Infrastructure.Persistence;

/// <summary>
/// Options bound from the <c>Persistence</c> configuration section.
/// </summary>
public sealed class PersistenceOptions
{
    /// <summary>
    /// The configuration section name.
    /// </summary>
    public const string SectionName = "Persistence";

    /// <summary>
    /// EF Core on PostgreSQL; requires <c>ConnectionStrings:ZonarHub</c>.
    /// </summary>
    public const string PostgreSqlProvider = "PostgreSql";

    /// <summary>
    /// The relational engine to use, case-insensitive. Supported values: <c>PostgreSql</c> (the default when the key
    /// is absent). Another engine is added as one more <see cref="Relational.IRelationalProvider"/>.
    /// </summary>
    public string Provider { get; init; } = PostgreSqlProvider;
}
