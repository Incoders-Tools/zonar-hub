using Microsoft.EntityFrameworkCore;
using ZonarHub.Application.Abstractions;
using ZonarHub.Domain.Sports;
using ZonarHub.Domain.Tenants;
using ZonarHub.Infrastructure.Persistence.Relational.Rows;

namespace ZonarHub.Infrastructure.Persistence.Relational.Repositories.Tenancy;

/// <summary>
/// <see cref="ITenantSportRepository"/> over <c>tenant_sports</c>. Replacing the enabled sports is tracked and
/// committed by the unit of work.
/// </summary>
internal sealed class TenantSportRepository(ZonarHubDbContext context, IClock clock) : ITenantSportRepository
{
    public async Task<IReadOnlyList<SportId>> GetEnabledSportIdsAsync(
        TenantId tenantId,
        CancellationToken cancellationToken = default)
    {
        var sportIds = await context.TenantSports.AsNoTracking()
            .Where(row => row.TenantId == tenantId.Value)
            .Select(row => row.SportId)
            .ToListAsync(cancellationToken);

        return sportIds.Distinct().Select(id => new SportId(id)).ToList();
    }

    public Task SetEnabledSportsAsync(
        TenantId tenantId,
        IEnumerable<SportId> sportIds,
        CancellationToken cancellationToken = default)
    {
        var tenant = tenantId.Value;
        var now = clock.UtcNow;
        var desired = sportIds
            .Distinct()
            .Select(id => new TenantSportRow { TenantId = tenant, SportId = id.Value, CreatedAtUtc = now })
            .ToList();

        return TrackedRows.ReplaceAsync(
            context,
            row => row.TenantId == tenant,
            desired,
            row => row.SportId,
            refresh: null,
            cancellationToken);
    }
}
