using MediatR;
using ZonarHub.Application.Abstractions;
using ZonarHub.Application.Features.AdminTournaments;
using ZonarHub.Domain.Common;
using ZonarHub.Domain.Organizations;
using ZonarHub.Domain.Teams;
using ZonarHub.Domain.Users;

namespace ZonarHub.Application.Features.Teams;

/// <summary>Creates an active, approved team of the organization (S1 of teams).</summary>
public sealed record CreateTeamCommand(Guid OrganizationId, TeamBody Body) : IRequest<Result<TeamResponse>>;

/// <remarks>
/// Order: tenant rule (<see cref="AdminTournamentErrors.Forbidden"/>), the <see cref="Team"/> rules (<c>teams.name_required</c>,
/// <c>name_too_long</c>, <c>field_too_long</c>, <c>too_many_members</c>, <c>invalid_member</c> for a repeated member,
/// <c>invalid_captain</c>), the <see cref="TeamReferences"/> (<see cref="TeamErrors.SportNotEnabled"/>,
/// <see cref="TeamErrors.UnknownCategory"/>, <see cref="TeamErrors.InvalidMember"/>), then the store's unique name
/// (<see cref="TeamErrors.NameTaken"/>). Nothing is written on a failure.
/// </remarks>
public sealed class CreateTeamHandler : IRequestHandler<CreateTeamCommand, Result<TeamResponse>>
{
    private readonly TournamentOrganizationAccess _access;
    private readonly ITeamRepository _teams;
    private readonly TeamReferences _references;
    private readonly IClock _clock;

    public CreateTeamHandler(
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

    public async Task<Result<TeamResponse>> Handle(CreateTeamCommand request, CancellationToken cancellationToken)
    {
        if (!await _access.CanAccessAsync(request.OrganizationId, cancellationToken))
            return Result.Failure<TeamResponse>(AdminTournamentErrors.Forbidden);

        var created = Team.Create(TeamId.New(), new OrganizationId(request.OrganizationId), TeamMapper.ToDetails(request.Body), _clock.UtcNow);
        if (created.IsFailure)
            return Result.Failure<TeamResponse>(created.Error);

        var members = await _references.CheckAsync(created.Value, cancellationToken);
        if (members.IsFailure)
            return Result.Failure<TeamResponse>(members.Error);

        var written = await PersistenceWrites.TryAsync(() => _teams.AddAsync(created.Value, cancellationToken));
        return written.IsFailure
            ? Result.Failure<TeamResponse>(written.Error)
            : Result.Success(TeamMapper.ToResponse(created.Value, members.Value));
    }
}
