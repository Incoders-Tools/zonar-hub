using MediatR;
using ZonarHub.Application.Abstractions;
using ZonarHub.Application.Features.AdminTournaments;
using ZonarHub.Domain.Common;
using ZonarHub.Domain.Organizations;
using ZonarHub.Domain.Teams;
using ZonarHub.Domain.Users;

namespace ZonarHub.Application.Features.Teams;

/// <summary>The organization's team; <see cref="TeamErrors.NotFound"/> also for a team of another organization.</summary>
public sealed record GetTeamQuery(Guid OrganizationId, Guid TeamId) : IRequest<Result<TeamResponse>>;

public sealed class GetTeamHandler : IRequestHandler<GetTeamQuery, Result<TeamResponse>>
{
    private readonly TournamentOrganizationAccess _access;
    private readonly ITeamRepository _teams;
    private readonly IPlayerRepository _players;

    public GetTeamHandler(
        ICurrentUser currentUser,
        IUserRepository users,
        IOrganizationRepository organizations,
        ITeamRepository teams,
        IPlayerRepository players)
    {
        _access = new TournamentOrganizationAccess(currentUser, users, organizations);
        _teams = teams;
        _players = players;
    }

    public async Task<Result<TeamResponse>> Handle(GetTeamQuery request, CancellationToken cancellationToken)
    {
        if (!await _access.CanAccessAsync(request.OrganizationId, cancellationToken))
            return Result.Failure<TeamResponse>(AdminTournamentErrors.Forbidden);

        var team = await _teams.GetByIdAsync(new OrganizationId(request.OrganizationId), new TeamId(request.TeamId), cancellationToken);
        return team is null
            ? Result.Failure<TeamResponse>(TeamErrors.NotFound)
            : Result.Success(TeamMapper.ToResponse(team, await TeamReferences.MembersAsync(_players, team, cancellationToken)));
    }
}
