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
    /// EF Core on PostgreSQL; requires <c>ConnectionStrings:ZonarHub</c>. The tracked <c>appsettings.json</c> default.
    /// </summary>
    public const string PostgreSqlProvider = "PostgreSql";

    /// <summary>
    /// The Supabase PostgREST adapter, kept until the relational repositories replace it.
    /// </summary>
    public const string SupabaseProvider = "Supabase";

    /// <summary>
    /// The persistence provider to activate, case-insensitive.
    /// Supported values: <c>PostgreSql</c> and <c>Supabase</c>. When the key is absent the value stays
    /// <c>Supabase</c> until the Supabase adapter is removed; <c>appsettings.json</c> sets <c>PostgreSql</c>.
    /// </summary>
    public string Provider { get; init; } = SupabaseProvider;
}
