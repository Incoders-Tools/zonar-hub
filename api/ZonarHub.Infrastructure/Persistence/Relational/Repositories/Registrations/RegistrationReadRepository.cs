using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using ZonarHub.Application.Abstractions;

namespace ZonarHub.Infrastructure.Persistence.Relational.Repositories.Registrations;

/// <summary>
/// Dashboard registration count, read from <c>tournament_registrations</c>: the organization's active registrations
/// (pending, confirmed or waitlisted; rejected and cancelled are not counted). A database failure yields 0, so the
/// dashboard still renders.
/// </summary>
internal sealed class RegistrationReadRepository(ZonarHubDbContext context) : IRegistrationReadRepository
{
    public async Task<int> CountByOrganizationAsync(Guid organizationId, CancellationToken cancellationToken = default)
    {
        try
        {
            return await context.TournamentRegistrations.AsNoTracking()
                .CountAsync(r => r.OrganizationId == organizationId && r.IsActive, cancellationToken);
        }
        catch (DbException)
        {
            return 0;
        }
    }
}
