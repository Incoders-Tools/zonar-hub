using ZonarHub.Application.Abstractions;
using ZonarHub.Domain.Common;
using ZonarHub.Domain.Courts;
using ZonarHub.Domain.Organizations;
using ZonarHub.Domain.Users;
using MediatR;

namespace ZonarHub.Application.Features.Courts.Delete;

public sealed class DeleteCourtHandler : IRequestHandler<DeleteCourtCommand, Result>
{
    private readonly CourtOrganizationAccess _access;
    private readonly ICourtRepository _courts;
    private readonly IUnitOfWork _unitOfWork;

    public DeleteCourtHandler(
        ICurrentUser currentUser,
        IUserRepository users,
        IOrganizationRepository organizations,
        ICourtRepository courts,
        IComplexRepository complexes,
        IUnitOfWork unitOfWork)
    {
        _access = new CourtOrganizationAccess(currentUser, users, organizations, complexes);
        _courts = courts;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result> Handle(DeleteCourtCommand request, CancellationToken cancellationToken)
    {
        var court = await _courts.GetByIdAsync(new CourtId(request.Id), cancellationToken);
        if (court is null)
        {
            return Result.Failure(CourtErrors.NotFound);
        }

        if (await _access.CheckComplexAsync(court.ComplexId, CourtErrors.NotFound, cancellationToken) is { } denied)
        {
            return Result.Failure(denied);
        }

        _courts.Remove(court);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
