using MediatR;
using ZonarHub.Application.Abstractions;
using ZonarHub.Application.Features.AdminTournaments;
using ZonarHub.Domain.Common;
using ZonarHub.Domain.Organizations;
using ZonarHub.Domain.Teams;
using ZonarHub.Domain.Users;

namespace ZonarHub.Application.Features.Teams;

/// <summary>
/// Replaces the details, members, captain and activity of the organization's team; its status is kept. Registrations
/// already made keep the members they were made with.
/// </summary>
public sealed record UpdateTeamCommand(Guid OrganizationId, Guid TeamId, TeamBody Body) : IRequest<Result<TeamResponse>>;

/// <remarks>
/// Same order and errors as <see cref="CreateTeamHandler"/>, after <see cref="TeamErrors.NotFound"/> for an unknown id or a
/// team of another organization. Nothing is written on a failure.
/// </remarks>
public sealed class UpdateTeamHandler : IRequestHandler<UpdateTeamCommand, Result<TeamResponse>>
{
    private readonly TournamentOrganizationAccess _access;
    private readonly ITeamRepository _teams;
    private readonly TeamReferences _references;
    private readonly IClock _clock;

    public UpdateTeamHandler(
        ICurrentUser currentUser,
        IUserRepository users,
        IOrganizationRepository organizations,
        ITeamRepository teams,
        IPlayerRepository players,
        IOrganizationSportRepository sports,
        ICategoryRepository categories,
        IClock clock)
    {
        _access = new TournamentOrganizationAccess(currentUser, users, organizations);
        _teams = teams;
        _references = new TeamReferences(players, sports, categories);
        _clock = clock;
    }

    public async Task<Result<TeamResponse>> Handle(UpdateTeamCommand request, CancellationToken cancellationToken)
    {
        if (!await _access.CanAccessAsync(request.OrganizationId, cancellationToken))
            return Result.Failure<TeamResponse>(AdminTournamentErrors.Forbidden);

        var team = await _teams.GetByIdAsync(new OrganizationId(request.OrganizationId), new TeamId(request.TeamId), cancellationToken);
        if (team is null)
            return Result.Failure<TeamResponse>(TeamErrors.NotFound);

        var updated = team.Update(TeamMapper.ToDetails(request.Body), request.Body.IsActive, _clock.UtcNow);
        if (updated.IsFailure)
            return Result.Failure<TeamResponse>(updated.Error);

        var members = await _references.CheckAsync(team, cancellationToken);
        if (members.IsFailure)
            return Result.Failure<TeamResponse>(members.Error);

        var written = await PersistenceWrites.TryAsync(() => _teams.UpdateAsync(team, cancellationToken));
        return written.IsFailure
            ? Result.Failure<TeamResponse>(written.Error)
            : Result.Success(TeamMapper.ToResponse(team, members.Value));
    }
}
