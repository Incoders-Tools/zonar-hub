using Microsoft.EntityFrameworkCore;
using ZonarHub.Application.Abstractions;
using ZonarHub.Infrastructure.Persistence.Relational.Rows;

namespace ZonarHub.Infrastructure.Persistence.Relational.Repositories.Tenancy;

/// <summary>
/// <see cref="IUserOrganizationPermissionRepository"/> over <c>user_organization_permissions</c>. Replacements and
/// removals are tracked and committed by the unit of work.
/// </summary>
internal sealed class UserOrganizationPermissionRepository(ZonarHubDbContext context, IClock clock)
    : IUserOrganizationPermissionRepository
{
    public async Task<IReadOnlyList<UserOrganizationPermission>> GetByUserIdAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var rows = await context.UserOrganizationPermissions.AsNoTracking()
            .Where(row => row.UserId == userId)
            .OrderBy(row => row.OrganizationId)
            .ThenBy(row => row.ToolKey)
            .Select(row => new { row.OrganizationId, row.ToolKey })
            .ToListAsync(cancellationToken);

        return rows.Select(row => new UserOrganizationPermission(row.OrganizationId, row.ToolKey)).ToList();
    }

    public async Task<IReadOnlyList<string>> GetToolKeysAsync(
        Guid userId,
        Guid organizationId,
        CancellationToken cancellationToken = default)
    {
        var toolKeys = await context.UserOrganizationPermissions.AsNoTracking()
            .Where(row => row.UserId == userId && row.OrganizationId == organizationId)
            .Select(row => row.ToolKey)
            .ToListAsync(cancellationToken);

        return toolKeys.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }

    /// <summary>
    /// Replaces the user's permissions. Entries without an organization or tool are dropped; tool keys are stored
    /// trimmed and lowercase, once per organization.
    /// </summary>
    public Task SetPermissionsAsync(
        Guid userId,
        IReadOnlyList<UserOrganizationPermission> permissions,
        CancellationToken cancellationToken = default)
    {
        var now = clock.UtcNow;
        var desired = permissions
            .Where(permission => permission.OrganizationId != Guid.Empty && !string.IsNullOrWhiteSpace(permission.ToolKey))
            .Select(permission => (permission.OrganizationId, ToolKey: permission.ToolKey.Trim().ToLowerInvariant()))
            .Distinct()
            .Select(permission => new UserOrganizationPermissionRow
            {
                UserId = userId,
                OrganizationId = permission.OrganizationId,
                ToolKey = permission.ToolKey,
                CreatedAtUtc = now,
                UpdatedAtUtc = now,
            })
            .ToList();

        return TrackedRows.ReplaceAsync(context, row => row.UserId == userId, desired, Key, refresh: null, cancellationToken);
    }

    public Task RemoveByUserIdAsync(Guid userId, CancellationToken cancellationToken = default) =>
        TrackedRows.ReplaceAsync(
            context,
            row => row.UserId == userId,
            Array.Empty<UserOrganizationPermissionRow>(),
            Key,
            refresh: null,
            cancellationToken);

    private static object Key(UserOrganizationPermissionRow row) => (row.OrganizationId, row.ToolKey);
}
