namespace ZonarHub.Infrastructure.Persistence.Relational.Rows;

/// <summary>
/// Row of <c>system_settings</c>: a global, tenant or user setting.
/// </summary>
public sealed class SystemSettingRow
{
    public Guid Id { get; set; }

    public string Key { get; set; } = string.Empty;

    public string Value { get; set; } = string.Empty;

    public string Scope { get; set; } = string.Empty;

    public Guid? TenantId { get; set; }

    public Guid? UserId { get; set; }

    /// <summary>Uniqueness key <c>lower(key)|scope|tenant_id or empty|user_id or empty</c>, set by the API.</summary>
    public string OwnerScopeKey { get; set; } = string.Empty;

    public DateTime CreatedAtUtc { get; set; }

    public DateTime UpdatedAtUtc { get; set; }
}
