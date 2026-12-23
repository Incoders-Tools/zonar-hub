using MediatR;
using ZonarHub.Application.Abstractions;
using ZonarHub.Domain.Common;
using ZonarHub.Application.Features.AdminTournaments;
using ZonarHub.Domain.Complexes;
using ZonarHub.Domain.Organizations;
using ZonarHub.Domain.Users;

namespace ZonarHub.Application.Features.Complexes.Delete;

public sealed record DeleteComplexCommand(Guid Id) : IRequest<Result>;

public sealed class DeleteComplexHandler : IRequestHandler<DeleteComplexCommand, Result>
{
    private readonly TournamentOrganizationAccess _access;
    private readonly IComplexRepository _complexes;

    public DeleteComplexHandler(
        ICurrentUser currentUser,
        IUserRepository users,
        IOrganizationRepository organizations,
        IComplexRepository complexes)
    {
        _access = new TournamentOrganizationAccess(currentUser, users, organizations);
        _complexes = complexes;
    }

    public async Task<Result> Handle(DeleteComplexCommand request, CancellationToken cancellationToken)
    {
        var id = new ComplexId(request.Id);
        var existing = await _complexes.GetByIdAsync(id, cancellationToken);
        if (existing is null)
            return Result.Failure(ComplexErrors.NotFound);

        if (!await _access.CanAccessAsync(existing.OrganizationId.Value, cancellationToken))
            return Result.Failure(AdminTournamentErrors.Forbidden);

        var deleted = await _complexes.DeleteAsync(id, cancellationToken);
        return deleted
            ? Result.Success()
            : Result.Failure(ComplexErrors.NotFound);
    }
}
