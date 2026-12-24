using MediatR;
using ZonarHub.Application.Abstractions;
using ZonarHub.Application.Features.AdminTournaments;
using ZonarHub.Domain.Common;
using ZonarHub.Domain.Organizations;
using ZonarHub.Domain.Teams;
using ZonarHub.Domain.Users;

namespace ZonarHub.Application.Features.Teams;

/// <summary>
/// Deletes the organization's team with its members (S1 of teams). Refused with <see cref="TeamErrors.InUse"/> while a
/// pending, confirmed or waitlisted registration references it; its rejected and cancelled registrations keep their players.
/// </summary>
public sealed record DeleteTeamCommand(Guid OrganizationId, Guid TeamId) : IRequest<Result>;

/// <remarks>Tenant rule, then the store decides: <see cref="TeamErrors.NotFound"/> or <see cref="TeamErrors.InUse"/>.</remarks>
public sealed class DeleteTeamHandler : IRequestHandler<DeleteTeamCommand, Result>
{
    private readonly TournamentOrganizationAccess _access;
    private readonly ITeamRepository _teams;

    public DeleteTeamHandler(
        ICurrentUser currentUser,
        IUserRepository users,
        IOrganizationRepository organizations,
        ITeamRepository teams)
    {
        _access = new TournamentOrganizationAccess(currentUser, users, organizations);
        _teams = teams;
    }

    public async Task<Result> Handle(DeleteTeamCommand request, CancellationToken cancellationToken)
    {
        if (!await _access.CanAccessAsync(request.OrganizationId, cancellationToken))
            return Result.Failure(AdminTournamentErrors.Forbidden);

        var deleted = await PersistenceWrites.TryAsync(
            () => _teams.DeleteAsync(new OrganizationId(request.OrganizationId), new TeamId(request.TeamId), cancellationToken));
        if (deleted.IsFailure)
            return Result.Failure(deleted.Error);

        return deleted.Value ? Result.Success() : Result.Failure(TeamErrors.NotFound);
    }
}
