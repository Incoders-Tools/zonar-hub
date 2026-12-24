using MediatR;
using ZonarHub.Application.Abstractions;
using ZonarHub.Application.Features.AdminTournaments;
using ZonarHub.Domain.Common;
using ZonarHub.Domain.Organizations;
using ZonarHub.Domain.Players;
using ZonarHub.Domain.Tournaments;
using ZonarHub.Domain.Users;

namespace ZonarHub.Application.Features.AdminDashboard.GetSummary;

/// <summary>
/// The organization's dashboard counters. <c>TotalPlayers</c> counts the organization's active, approved players of the
/// players table (inactive, pending approval and rejected players are left out), not user accounts with the player role:
/// players are registered by the organization and most never have an account (L2 of
/// <c>registration-and-admin-polish.md</c>). <c>AdminCount</c> counts active admin users of the organization (own or
/// assigned); <c>TotalRegistrations</c> its pending, confirmed and waitlisted registrations.
/// </summary>
public sealed class GetAdminDashboardSummaryHandler
    : IRequestHandler<GetAdminDashboardSummaryQuery, Result<AdminDashboardSummaryResponse>>
{
    private const int UserPageSize = 200;

    private readonly TournamentOrganizationAccess _access;
    private readonly IOrganizationRepository _organizations;
    private readonly IComplexRepository _complexes;
    private readonly ICourtRepository _courts;
    private readonly ITournamentRepository _tournaments;
    private readonly IUserRepository _users;
    private readonly IUserOrganizationAssignmentRepository _assignments;
    private readonly IOrganizationSportRepository _organizationSports;
    private readonly IRegistrationReadRepository _registrations;
    private readonly IPlayerRepository _players;

    public GetAdminDashboardSummaryHandler(
        ICurrentUser currentUser,
        IOrganizationRepository organizations,
        IComplexRepository complexes,
        ICourtRepository courts,
        ITournamentRepository tournaments,
        IUserRepository users,
        IUserOrganizationAssignmentRepository assignments,
        IOrganizationSportRepository organizationSports,
        IRegistrationReadRepository registrations,
        IPlayerRepository players)
    {
        _access = new TournamentOrganizationAccess(currentUser, users, organizations);
        _organizations = organizations;
        _complexes = complexes;
        _courts = courts;
        _tournaments = tournaments;
        _users = users;
        _assignments = assignments;
        _organizationSports = organizationSports;
        _registrations = registrations;
        _players = players;
    }

    public async Task<Result<AdminDashboardSummaryResponse>> Handle(
        GetAdminDashboardSummaryQuery request,
        CancellationToken cancellationToken)
    {
        if (request.OrganizationId == Guid.Empty)
        {
            return Result.Failure<AdminDashboardSummaryResponse>(AdminDashboardErrors.OrganizationRequired);
        }

        var organizationId = new OrganizationId(request.OrganizationId);
        var organization = await _organizations.GetByIdAsync(organizationId, cancellationToken);
        if (organization is null)
        {
            return Result.Failure<AdminDashboardSummaryResponse>(AdminDashboardErrors.OrganizationNotFound);
        }

        if (!await _access.CanAccessAsync(request.OrganizationId, cancellationToken))
        {
            return Result.Failure<AdminDashboardSummaryResponse>(AdminTournamentErrors.Forbidden);
        }

        // The repositories share the request's DbContext, which runs one query at a time: await each in turn.
        var tournaments = await _tournaments.ListByOrganizationAsync(organizationId, cancellationToken);
        var complexes = await _complexes.ListByOrganizationAsync(organizationId, cancellationToken);
        var enabledSportIds = await _organizationSports.GetEnabledSportIdsAsync(organizationId, cancellationToken);
        var registrationsCount = await _registrations.CountByOrganizationAsync(request.OrganizationId, cancellationToken);
        var activeAdmins = await ListUsersByRoleAsync(UserRole.Admin, cancellationToken);
        var players = await _players.SearchAsync(
            new PlayerSearch(organizationId, null, IsActive: true, Page: 1, PageSize: 1, Statuses: [PlayerStatus.Active]),
            cancellationToken);

        var courtCount = 0;
        foreach (var complex in complexes)
        {
            courtCount += (await _courts.ListByComplexIdAsync(complex.Id, cancellationToken)).Count;
        }

        var adminCount = await CountUsersInOrganizationAsync(
            activeAdmins,
            request.OrganizationId,
            cancellationToken);

        var summary = new AdminDashboardSummaryResponse(
            OrganizationId: request.OrganizationId,
            TotalTournaments: tournaments.Count,
            ActiveTournaments: tournaments.Count(t => t.Status is TournamentStatus.Upcoming or TournamentStatus.Active),
            FinishedTournaments: tournaments.Count(t => t.Status == TournamentStatus.Finished),
            TotalPlayers: players.TotalCount,
            TotalRegistrations: registrationsCount,
            ComplexCount: complexes.Count,
            CourtCount: courtCount,
            AdminCount: adminCount,
            ActiveSportsCount: enabledSportIds.Count);

        return Result.Success(summary);
    }

    private async Task<IReadOnlyList<User>> ListUsersByRoleAsync(
        UserRole role,
        CancellationToken cancellationToken)
    {
        var page = 1;
        var users = new List<User>();

        while (true)
        {
            var (items, totalCount) = await _users.ListAsync(
                new UserQuery(
                    TenantId: null,
                    Search: null,
                    Role: role,
                    IsActive: true,
                    Page: page,
                    PageSize: UserPageSize),
                cancellationToken);

            if (items.Count == 0)
            {
                break;
            }

            users.AddRange(items);

            if (users.Count >= totalCount)
            {
                break;
            }

            page += 1;
        }

        return users;
    }

    private async Task<int> CountUsersInOrganizationAsync(
        IReadOnlyList<User> users,
        Guid organizationId,
        CancellationToken cancellationToken)
    {
        if (users.Count == 0)
        {
            return 0;
        }

        var userIds = users.Select(user => user.Id.Value).ToList();
        var assignments = await _assignments.GetOrganizationIdsByUserIdsAsync(userIds, cancellationToken);

        var count = 0;
        foreach (var user in users)
        {
            if (user.OrganizationId == organizationId)
            {
                count += 1;
                continue;
            }

            if (assignments.TryGetValue(user.Id.Value, out var assignedIds) && assignedIds.Contains(organizationId))
            {
                count += 1;
            }
        }

        return count;
    }
}
