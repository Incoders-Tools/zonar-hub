using ZonarHub.Application.Abstractions;
using ZonarHub.Application.Features.AdminTournaments;
using ZonarHub.Domain.Common;
using ZonarHub.Domain.Organizations;
using ZonarHub.Domain.Users;
using MediatR;

namespace ZonarHub.Application.Features.Courts.GetAll;

/// <summary>Lists every court across organizations; only system administrators may do it.</summary>
public sealed class GetAllCourtsHandler : IRequestHandler<GetAllCourtsQuery, Result<IReadOnlyList<CourtDto>>>
{
    private readonly CourtOrganizationAccess _access;
    private readonly ICourtRepository _courts;

    public GetAllCourtsHandler(
        ICurrentUser currentUser,
        IUserRepository users,
        IOrganizationRepository organizations,
        ICourtRepository courts,
        IComplexRepository complexes)
    {
        _access = new CourtOrganizationAccess(currentUser, users, organizations, complexes);
        _courts = courts;
    }

    public async Task<Result<IReadOnlyList<CourtDto>>> Handle(GetAllCourtsQuery request, CancellationToken cancellationToken)
    {
        if (!await _access.IsSystemAdminAsync(cancellationToken))
        {
            return Result.Failure<IReadOnlyList<CourtDto>>(AdminTournamentErrors.Forbidden);
        }

        var courts = await _courts.GetAllAsync(cancellationToken);

        IReadOnlyList<CourtDto> dtos = courts.Select(c => new CourtDto(
            c.Id.Value,
            c.ComplexId.Value,
            c.Name,
            c.IsActive,
            c.CreatedAtUtc, c.IsIndoor, c.SurfaceType, c.SportIds))
            .ToList();
        return Result.Success(dtos);
    }
}
