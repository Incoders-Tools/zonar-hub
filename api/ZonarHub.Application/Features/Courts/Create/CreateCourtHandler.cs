using ZonarHub.Application.Abstractions;
using ZonarHub.Domain.Common;
using ZonarHub.Domain.Complexes;
using ZonarHub.Domain.Courts;
using ZonarHub.Domain.Organizations;
using ZonarHub.Domain.Users;
using MediatR;

namespace ZonarHub.Application.Features.Courts.Create;

public sealed class CreateCourtHandler : IRequestHandler<CreateCourtCommand, Result<Guid>>
{
    private readonly CourtOrganizationAccess _access;
    private readonly ICourtRepository _courts;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IClock _clock;

    public CreateCourtHandler(
        ICurrentUser currentUser,
        IUserRepository users,
        IOrganizationRepository organizations,
        ICourtRepository courts,
        IComplexRepository complexes,
        IUnitOfWork unitOfWork,
        IClock clock)
    {
        _access = new CourtOrganizationAccess(currentUser, users, organizations, complexes);
        _courts = courts;
        _unitOfWork = unitOfWork;
        _clock = clock;
    }

    public async Task<Result<Guid>> Handle(CreateCourtCommand request, CancellationToken cancellationToken)
    {
        var complexId = new ComplexId(request.ComplexId);

        if (await _access.CheckComplexAsync(complexId, ComplexErrors.NotFound, cancellationToken) is { } denied)
        {
            return Result.Failure<Guid>(denied);
        }

        var courtResult = Court.Create(
            CourtId.New(),
            complexId,
            request.Name,
            _clock.UtcNow);

        if (courtResult.IsFailure)
        {
            return Result.Failure<Guid>(courtResult.Error);
        }

        await _courts.AddAsync(courtResult.Value, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(courtResult.Value.Id.Value);
    }
}
