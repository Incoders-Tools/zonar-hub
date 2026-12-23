using MediatR;
using ZonarHub.Application.Abstractions;
using ZonarHub.Domain.Common;
using ZonarHub.Domain.Complexes;
using ZonarHub.Application.Features.AdminTournaments;
using ZonarHub.Domain.Organizations;
using ZonarHub.Domain.Users;

namespace ZonarHub.Application.Features.Complexes.GetAll;

public sealed class GetComplexesHandler : IRequestHandler<GetComplexesQuery, Result<IReadOnlyList<ComplexResponse>>>
{
    private readonly TournamentOrganizationAccess _access;
    private readonly IComplexRepository _complexes;

    public GetComplexesHandler(
        ICurrentUser currentUser,
        IUserRepository users,
        IOrganizationRepository organizations,
        IComplexRepository complexes)
    {
        _access = new TournamentOrganizationAccess(currentUser, users, organizations);
        _complexes = complexes;
    }

    public async Task<Result<IReadOnlyList<ComplexResponse>>> Handle(
        GetComplexesQuery request,
        CancellationToken cancellationToken)
    {
        if (request.OrganizationId == Guid.Empty)
            return Result.Failure<IReadOnlyList<ComplexResponse>>(ComplexErrors.OrganizationIdRequired);

        if (!await _access.CanAccessAsync(request.OrganizationId, cancellationToken))
            return Result.Failure<IReadOnlyList<ComplexResponse>>(AdminTournamentErrors.Forbidden);

        var orgId = new OrganizationId(request.OrganizationId);
        var complexes = await _complexes.ListByOrganizationAsync(orgId, cancellationToken);
        IReadOnlyList<ComplexResponse> response = complexes.Select(ComplexResponse.FromDomain).ToList();

        return Result.Success(response);
    }
}
