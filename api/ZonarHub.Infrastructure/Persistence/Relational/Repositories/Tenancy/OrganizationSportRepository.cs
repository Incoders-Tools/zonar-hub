using Microsoft.EntityFrameworkCore;
using ZonarHub.Application.Abstractions;
using ZonarHub.Domain.Organizations;
using ZonarHub.Domain.Sports;
using ZonarHub.Infrastructure.Persistence.Relational.Rows;

namespace ZonarHub.Infrastructure.Persistence.Relational.Repositories.Tenancy;

/// <summary>
/// <see cref="IOrganizationSportRepository"/> over <c>organization_sports</c>. Replacing the enabled sports is tracked
/// and committed by the unit of work.
/// </summary>
internal sealed class OrganizationSportRepository(ZonarHubDbContext context, IClock clock) : IOrganizationSportRepository
{
    public async Task<IReadOnlyList<SportId>> GetEnabledSportIdsAsync(
        OrganizationId organizationId,
        CancellationToken cancellationToken = default)
    {
        var sportIds = await context.OrganizationSports.AsNoTracking()
            .Where(row => row.OrganizationId == organizationId.Value)
            .Select(row => row.SportId)
            .ToListAsync(cancellationToken);

        return sportIds.Distinct().Select(id => new SportId(id)).ToList();
    }

    public Task SetEnabledSportsAsync(
        OrganizationId organizationId,
        IEnumerable<SportId> sportIds,
        CancellationToken cancellationToken = default)
    {
        var organization = organizationId.Value;
        var now = clock.UtcNow;
        var desired = sportIds
            .Distinct()
            .Select(id => new OrganizationSportRow { OrganizationId = organization, SportId = id.Value, CreatedAtUtc = now })
            .ToList();

        return TrackedRows.ReplaceAsync(
            context,
            row => row.OrganizationId == organization,
            desired,
            row => row.SportId,
            refresh: null,
            cancellationToken);
    }
}
