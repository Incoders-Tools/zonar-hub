using Microsoft.EntityFrameworkCore;
using ZonarHub.Application.Abstractions;
using ZonarHub.Domain.SystemSettings;
using ZonarHub.Infrastructure.Persistence.Relational.Rows;

namespace ZonarHub.Infrastructure.Persistence.Relational.Repositories.Catalog;

/// <summary>
/// The scoped system settings. Writes are tracked and stored by <see cref="IUnitOfWork.SaveChangesAsync"/>; every
/// written row carries its <see cref="SystemSettingRow.OwnerScopeKey"/>, which the unique index
/// <c>ux_system_settings_scope_key_owner</c> keeps unique (one key per scope and owner, ignoring case).
/// </summary>
internal sealed class SystemSettingRepository(ZonarHubDbContext context) : ISystemSettingRepository
{
    public async Task<SystemSetting?> GetByIdAsync(SystemSettingId id, CancellationToken cancellationToken = default)
    {
        var row = await context.SystemSettings.AsNoTracking().FirstOrDefaultAsync(s => s.Id == id.Value, cancellationToken);
        return row is null ? null : ToDomain(row);
    }

    public async Task<SystemSetting?> GetByKeyAsync(
        string key,
        SystemSettingScope scope,
        Guid? tenantId,
        Guid? userId,
        CancellationToken cancellationToken = default)
    {
        var ownerScopeKey = OwnerScopeKey(key.Trim(), ToScopeStorage(scope), tenantId, userId);
        var row = await context.SystemSettings.AsNoTracking()
            .FirstOrDefaultAsync(s => s.OwnerScopeKey == ownerScopeKey, cancellationToken);

        return row is null ? null : ToDomain(row);
    }

    public async Task<(IReadOnlyList<SystemSetting> Items, int TotalCount)> ListAsync(
        SystemSettingQuery query,
        CancellationToken cancellationToken = default)
    {
        var rows = context.SystemSettings.AsNoTracking();

        if (query.Scope is { } scope)
        {
            var storage = ToScopeStorage(scope);
            rows = rows.Where(s => s.Scope == storage);
        }

        if (query.TenantId is { } tenantId)
        {
            rows = rows.Where(s => s.TenantId == tenantId);
        }

        if (query.UserId is { } userId)
        {
            rows = rows.Where(s => s.UserId == userId);
        }

        if (CatalogRowWrites.ContainsTerm(query.KeyContains) is { } key)
        {
            rows = rows.Where(s => s.Key.ToLower().Contains(key));
        }

        var totalCount = await rows.CountAsync(cancellationToken);
        var page = await rows
            .OrderBy(s => s.Key)
            .ThenBy(s => s.CreatedAtUtc)
            .Page(query.Page, query.PageSize)
            .ToListAsync(cancellationToken);

        return (page.Select(ToDomain).ToList(), totalCount);
    }

    public Task AddAsync(SystemSetting setting, CancellationToken cancellationToken = default)
    {
        context.SystemSettings.Add(ToRow(setting));
        return Task.CompletedTask;
    }

    public void Update(SystemSetting setting) =>
        context.TrackPatch(
            setting.Id.Value,
            ToRow(setting),
            nameof(SystemSettingRow.Key),
            nameof(SystemSettingRow.Value),
            nameof(SystemSettingRow.Scope),
            nameof(SystemSettingRow.TenantId),
            nameof(SystemSettingRow.UserId),
            nameof(SystemSettingRow.OwnerScopeKey),
            nameof(SystemSettingRow.UpdatedAtUtc));

    public void Remove(SystemSetting setting) =>
        context.TrackDelete(setting.Id.Value, () => new SystemSettingRow { Id = setting.Id.Value });

    /// <summary>
    /// <c>lower(key)|scope|tenant_id or empty|user_id or empty</c>, identifiers in their 36-character form.
    /// </summary>
    internal static string OwnerScopeKey(string key, string scope, Guid? tenantId, Guid? userId) =>
        $"{key.ToLowerInvariant()}|{scope}|{tenantId?.ToString() ?? string.Empty}|{userId?.ToString() ?? string.Empty}";

    private static string ToScopeStorage(SystemSettingScope scope) => scope switch
    {
        SystemSettingScope.Tenant => "tenant",
        SystemSettingScope.User => "user",
        _ => "global",
    };

    private static SystemSettingScope ParseScope(string value) => value.ToLowerInvariant() switch
    {
        "tenant" => SystemSettingScope.Tenant,
        "user" => SystemSettingScope.User,
        _ => SystemSettingScope.Global,
    };

    private static SystemSetting ToDomain(SystemSettingRow row) =>
        SystemSetting.Reconstitute(
            new SystemSettingId(row.Id),
            row.Key,
            row.Value,
            ParseScope(row.Scope),
            row.TenantId,
            row.UserId,
            row.CreatedAtUtc,
            row.UpdatedAtUtc);

    private static SystemSettingRow ToRow(SystemSetting setting)
    {
        var scope = ToScopeStorage(setting.Scope);
        return new()
        {
            Id = setting.Id.Value,
            Key = setting.Key,
            Value = setting.Value,
            Scope = scope,
            TenantId = setting.TenantId,
            UserId = setting.UserId,
            OwnerScopeKey = OwnerScopeKey(setting.Key, scope, setting.TenantId, setting.UserId),
            CreatedAtUtc = setting.CreatedAtUtc,
            UpdatedAtUtc = setting.UpdatedAtUtc,
        };
    }
}
