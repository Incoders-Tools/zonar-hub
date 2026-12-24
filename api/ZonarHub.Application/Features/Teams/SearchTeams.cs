using MediatR;
using ZonarHub.Application.Abstractions;
using ZonarHub.Application.Common.Pagination;
using ZonarHub.Application.Features.AdminTournaments;
using ZonarHub.Domain.Common;
using ZonarHub.Domain.Organizations;
using ZonarHub.Domain.Sports;
using ZonarHub.Domain.Teams;
using ZonarHub.Domain.Users;

namespace ZonarHub.Application.Features.Teams;

/// <summary>One page of the organization's teams ordered by name and id (S1 of teams).</summary>
/// <param name="SportId">Only teams of this sport; null for every sport.</param>
/// <param name="Status">Only teams in this <see cref="TeamApiNames"/> status; null for every status except <c>rejected</c>.</param>
/// <param name="Search">Contains match on the name (case-insensitive); blank for all.</param>
public sealed record SearchTeamsQuery(Guid OrganizationId, Guid? SportId, string? Status, string? Search, int Page, int PageSize)
    : IRequest<Result<PageResult<TeamResponse>>>;

/// <remarks>
/// Applies the tenant rule of <see cref="TournamentOrganizationAccess"/> (<see cref="AdminTournamentErrors.Forbidden"/>), then
/// <see cref="TeamErrors.InvalidStatus"/> for an unknown status. Page and size are normalized as <see cref="PageRequest"/>.
/// </remarks>
public sealed class SearchTeamsHandler : IRequestHandler<SearchTeamsQuery, Result<PageResult<TeamResponse>>>
{
    /// <summary>The teams listed without a status filter: rejected ones are left out.</summary>
    private static readonly TeamStatus[] DefaultStatuses = [TeamStatus.Active, TeamStatus.PendingApproval];

    private readonly TournamentOrganizationAccess _access;
    private readonly ITeamRepository _teams;
    private readonly IPlayerRepository _players;

    public SearchTeamsHandler(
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

    public async Task<Result<PageResult<TeamResponse>>> Handle(SearchTeamsQuery request, CancellationToken cancellationToken)
    {
        if (!await _access.CanAccessAsync(request.OrganizationId, cancellationToken))
            return Result.Failure<PageResult<TeamResponse>>(AdminTournamentErrors.Forbidden);

        IReadOnlyCollection<TeamStatus> statuses = DefaultStatuses;
        if (request.Status is not null)
        {
            if (!TeamApiNames.TryParse(request.Status, out var status))
                return Result.Failure<PageResult<TeamResponse>>(TeamErrors.InvalidStatus);
            statuses = [status];
        }

        var page = await _teams.SearchAsync(
            new TeamSearch(
                new OrganizationId(request.OrganizationId),
                request.SportId is { } sport ? new SportId(sport) : null,
                request.Search,
                request.Page,
                request.PageSize,
                statuses),
            cancellationToken);
        var members = await TeamReferences.MembersAsync(_players, page.Items, cancellationToken);
        return Result.Success(new PageResult<TeamResponse>(
            page.Items.Select(team => TeamMapper.ToResponse(team, members)).ToList(), page.Page, page.PageSize, page.TotalCount));
    }
}
