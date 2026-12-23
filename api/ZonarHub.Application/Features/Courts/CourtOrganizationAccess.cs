using ZonarHub.Application.Abstractions;
using ZonarHub.Application.Features.AdminTournaments;
using ZonarHub.Domain.Common;
using ZonarHub.Domain.Complexes;
using ZonarHub.Domain.Organizations;

namespace ZonarHub.Application.Features.Courts;

/// <summary>
/// Applies <see cref="TournamentOrganizationAccess"/> to courts: a court belongs to the organization of its complex,
/// so the complex is resolved first and its organization decides the access.
/// </summary>
internal sealed class CourtOrganizationAccess
{
    private readonly TournamentOrganizationAccess _access;
    private readonly IComplexRepository _complexes;

    public CourtOrganizationAccess(
        ICurrentUser currentUser,
        IUserRepository users,
        IOrganizationRepository organizations,
        IComplexRepository complexes)
    {
        _access = new TournamentOrganizationAccess(currentUser, users, organizations);
        _complexes = complexes;
    }

    /// <summary>
    /// Returns <paramref name="notFound"/> when the complex does not exist, <see cref="AdminTournamentErrors.Forbidden"/>
    /// when the caller may not access its organization, and <see langword="null"/> when access is granted.
    /// </summary>
    public async Task<Error?> CheckComplexAsync(ComplexId complexId, Error notFound, CancellationToken cancellationToken)
    {
        var complex = await _complexes.GetByIdAsync(complexId, cancellationToken);
        if (complex is null)
        {
            return notFound;
        }

        return await _access.CanAccessAsync(complex.OrganizationId.Value, cancellationToken)
            ? null
            : AdminTournamentErrors.Forbidden;
    }

    /// <summary>Only system administrators may read every court across organizations.</summary>
    public Task<bool> IsSystemAdminAsync(CancellationToken cancellationToken) =>
        _access.IsSystemAdminAsync(cancellationToken);
}
