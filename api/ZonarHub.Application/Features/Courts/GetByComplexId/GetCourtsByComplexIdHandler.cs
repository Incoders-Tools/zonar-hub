using ZonarHub.Application.Abstractions;
using ZonarHub.Application.Features.Courts.GetAll;
using ZonarHub.Domain.Common;
using ZonarHub.Domain.Complexes;
using ZonarHub.Domain.Organizations;
using ZonarHub.Domain.Users;
using MediatR;

namespace ZonarHub.Application.Features.Courts.GetByComplexId;

public sealed class GetCourtsByComplexIdHandler : IRequestHandler<GetCourtsByComplexIdQuery, Result<IReadOnlyList<CourtDto>>>
{
    private readonly CourtOrganizationAccess _access;
    private readonly ICourtRepository _courts;

    public GetCourtsByComplexIdHandler(
        ICurrentUser currentUser,
        IUserRepository users,
        IOrganizationRepository organizations,
        ICourtRepository courts,
        IComplexRepository complexes)
    {
        _access = new CourtOrganizationAccess(currentUser, users, organizations, complexes);
        _courts = courts;
    }

    public async Task<Result<IReadOnlyList<CourtDto>>> Handle(GetCourtsByComplexIdQuery request, CancellationToken cancellationToken)
    {
        var complexId = new ComplexId(request.ComplexId);

        if (await _access.CheckComplexAsync(complexId, ComplexErrors.NotFound, cancellationToken) is { } denied)
        {
            return Result.Failure<IReadOnlyList<CourtDto>>(denied);
        }

        var courts = await _courts.ListByComplexIdAsync(complexId, cancellationToken);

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
