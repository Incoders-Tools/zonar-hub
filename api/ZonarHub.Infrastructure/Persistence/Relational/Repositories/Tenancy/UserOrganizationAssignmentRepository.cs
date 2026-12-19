using Microsoft.EntityFrameworkCore;
using ZonarHub.Application.Abstractions;
using ZonarHub.Infrastructure.Persistence.Relational.Rows;

namespace ZonarHub.Infrastructure.Persistence.Relational.Repositories.Tenancy;

/// <summary>
/// <see cref="IUserOrganizationAssignmentRepository"/> over <c>user_organization_assignments</c>. Replacements and
/// removals are tracked and committed by the unit of work.
/// </summary>
internal sealed class UserOrganizationAssignmentRepository(ZonarHubDbContext context, IClock clock)
    : IUserOrganizationAssignmentRepository
{
    public async Task<IReadOnlyList<Guid>> GetOrganizationIdsByUserIdAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var organizationIds = await context.UserOrganizationAssignments.AsNoTracking()
            .Where(row => row.UserId == userId)
            .OrderBy(row => row.SortOrder)
            .Select(row => row.OrganizationId)
            .ToListAsync(cancellationToken);

        return organizationIds.Distinct().ToList();
    }

    public async Task<IReadOnlyDictionary<Guid, IReadOnlyList<Guid>>> GetOrganizationIdsByUserIdsAsync(
        IReadOnlyCollection<Guid> userIds,
        CancellationToken cancellationToken = default)
    {
        var result = userIds.ToDictionary(id => id, _ => (IReadOnlyList<Guid>)Array.Empty<Guid>());

        if (userIds.Count == 0)
        {
            return result;
        }

        var rows = await context.UserOrganizationAssignments.AsNoTracking()
            .Where(row => userIds.Contains(row.UserId))
            .OrderBy(row => row.SortOrder)
            .Select(row => new { row.UserId, row.OrganizationId })
            .ToListAsync(cancellationToken);

        foreach (var group in rows.GroupBy(row => row.UserId))
        {
            result[group.Key] = group.Select(row => row.OrganizationId).Distinct().ToList();
        }

        return result;
    }

    /// <summary>
    /// Replaces the user's assignments; the list order becomes <c>sort_order</c>.
    /// </summary>
    public Task SetOrganizationIdsAsync(
        Guid userId,
        IReadOnlyList<Guid> organizationIds,
        CancellationToken cancellationToken = default)
    {
        var now = clock.UtcNow;
        var desired = organizationIds
            .Distinct()
            .Select((organizationId, index) => new UserOrganizationAssignmentRow
            {
                UserId = userId,
                OrganizationId = organizationId,
                SortOrder = index,
                CreatedAtUtc = now,
            })
            .ToList();

        return TrackedRows.ReplaceAsync(
            context,
            row => row.UserId == userId,
            desired,
            row => row.OrganizationId,
            (stored, wanted) => stored.SortOrder = wanted.SortOrder,
            cancellationToken);
    }

    public Task RemoveByUserIdAsync(Guid userId, CancellationToken cancellationToken = default) =>
        TrackedRows.ReplaceAsync(
            context,
            row => row.UserId == userId,
            Array.Empty<UserOrganizationAssignmentRow>(),
            row => row.OrganizationId,
            refresh: null,
            cancellationToken);
}
