using ZonarHub.Application.Abstractions;
using ZonarHub.Application.Features.Courts.GetAll;
using ZonarHub.Domain.Common;
using ZonarHub.Domain.Courts;
using ZonarHub.Domain.Organizations;
using ZonarHub.Domain.Users;
using MediatR;

namespace ZonarHub.Application.Features.Courts.GetById;

public sealed class GetCourtByIdHandler : IRequestHandler<GetCourtByIdQuery, Result<CourtDto>>
{
    private readonly CourtOrganizationAccess _access;
    private readonly ICourtRepository _courts;

    public GetCourtByIdHandler(
        ICurrentUser currentUser,
        IUserRepository users,
        IOrganizationRepository organizations,
        ICourtRepository courts,
        IComplexRepository complexes)
    {
        _access = new CourtOrganizationAccess(currentUser, users, organizations, complexes);
        _courts = courts;
    }

    public async Task<Result<CourtDto>> Handle(GetCourtByIdQuery request, CancellationToken cancellationToken)
    {
        var court = await _courts.GetByIdAsync(new CourtId(request.Id), cancellationToken);
        if (court is null)
        {
            return Result.Failure<CourtDto>(CourtErrors.NotFound);
        }

        if (await _access.CheckComplexAsync(court.ComplexId, CourtErrors.NotFound, cancellationToken) is { } denied)
        {
            return Result.Failure<CourtDto>(denied);
        }

        var dto = new CourtDto(
            court.Id.Value,
            court.ComplexId.Value,
            court.Name,
            court.IsActive,
            court.CreatedAtUtc, court.IsIndoor, court.SurfaceType, court.SportIds);

        return Result.Success(dto);
    }
}
