using MediatR;
using ZonarHub.Application.Abstractions;
using ZonarHub.Application.Features.AdminTournaments;
using ZonarHub.Application.Features.Players;
using ZonarHub.Application.Features.TournamentRegistrations;
using ZonarHub.Domain.Common;
using ZonarHub.Domain.Organizations;
using ZonarHub.Domain.Teams;
using ZonarHub.Domain.Users;

namespace ZonarHub.Application.Features.Teams;

/// <summary>Approves a team pending approval (or a rejected one): it becomes <c>active</c> (S2 of teams).</summary>
public sealed record ApproveTeamCommand(Guid OrganizationId, Guid TeamId) : IRequest<Result>;

/// <summary>
/// Rejects a team pending approval: it becomes <c>rejected</c> and its registrations still waiting for the organizer
/// (<c>pending</c> or <c>waitlisted</c>, in any tournament of the organization) are cancelled.
/// </summary>
public sealed record RejectTeamCommand(Guid OrganizationId, Guid TeamId) : IRequest<Result>;

/// <remarks>
/// Tenant rule (<see cref="AdminTournamentErrors.Forbidden"/>), then <see cref="TeamErrors.NotFound"/> for an unknown id or a
/// team of another organization. An approved team is left as it is (nothing written); its members keep their own approval.
/// </remarks>
public sealed class ApproveTeamHandler : IRequestHandler<ApproveTeamCommand, Result>
{
    private readonly TournamentOrganizationAccess _access;
    private readonly ITeamRepository _teams;
    private readonly IClock _clock;

    public ApproveTeamHandler(
        ICurrentUser currentUser,
        IUserRepository users,
        IOrganizationRepository organizations,
        ITeamRepository teams,
        IClock clock)
    {
        _access = new TournamentOrganizationAccess(currentUser, users, organizations);
        _teams = teams;
        _clock = clock;
    }

    public async Task<Result> Handle(ApproveTeamCommand request, CancellationToken cancellationToken)
    {
        if (!await _access.CanAccessAsync(request.OrganizationId, cancellationToken))
            return Result.Failure(AdminTournamentErrors.Forbidden);

        var team = await _teams.GetByIdAsync(new OrganizationId(request.OrganizationId), new TeamId(request.TeamId), cancellationToken);
        if (team is null)
            return Result.Failure(TeamErrors.NotFound);

        if (team.Status == TeamStatus.Active)
            return Result.Success();

        team.Approve(_clock.UtcNow);
        return await PendingTeamApprovals.WriteStatusAsync(_teams, team, cancellationToken);
    }
}

/// <remarks>
/// Tenant rule and <see cref="TeamErrors.NotFound"/> as in <see cref="ApproveTeamHandler"/>; an approved team is
/// <see cref="TeamErrors.InvalidStatusTransition"/> and a rejected one is left as it is, both without writing. The open
/// registrations are cancelled before the team is marked rejected (<see cref="OpenRegistrationCancellation"/>), so a refused
/// cancellation leaves the team pending and the request can be repeated.
/// </remarks>
public sealed class RejectTeamHandler : IRequestHandler<RejectTeamCommand, Result>
{
    private readonly TournamentOrganizationAccess _access;
    private readonly ITeamRepository _teams;
    private readonly ITournamentRegistrationRepository _registrations;
    private readonly IClock _clock;

    public RejectTeamHandler(
        ICurrentUser currentUser,
        IUserRepository users,
        IOrganizationRepository organizations,
        ITeamRepository teams,
        ITournamentRegistrationRepository registrations,
        IClock clock)
    {
        _access = new TournamentOrganizationAccess(currentUser, users, organizations);
        _teams = teams;
        _registrations = registrations;
        _clock = clock;
    }

    public async Task<Result> Handle(RejectTeamCommand request, CancellationToken cancellationToken)
    {
        if (!await _access.CanAccessAsync(request.OrganizationId, cancellationToken))
            return Result.Failure(AdminTournamentErrors.Forbidden);

        var team = await _teams.GetByIdAsync(new OrganizationId(request.OrganizationId), new TeamId(request.TeamId), cancellationToken);
        if (team is null)
            return Result.Failure(TeamErrors.NotFound);

        if (team.Status == TeamStatus.Rejected)
            return Result.Success();

        var rejected = team.Reject(_clock.UtcNow);
        if (rejected.IsFailure)
            return rejected;

        var open = await _registrations.ListByTeamAsync(
            request.OrganizationId, team.Id, OpenRegistrationCancellation.OpenStatuses, cancellationToken);
        var cancelled = await OpenRegistrationCancellation.CancelAllAsync(_registrations, open, cancellationToken);
        if (cancelled.IsFailure)
            return cancelled;

        return await PendingTeamApprovals.WriteStatusAsync(_teams, team, cancellationToken);
    }
}

/// <summary>
/// The approval a confirmation implies (S2 of teams): confirming a team registration approves the team when it is pending
/// approval, and its members pending approval (<see cref="PendingPlayerApprovals"/>). Shared by the backoffice create and the
/// confirm transition.
/// </summary>
internal static class PendingTeamApprovals
{
    /// <summary>
    /// Approves the organization's team when it is pending approval (a team the store no longer has is skipped) and its
    /// members pending approval.
    /// </summary>
    public static async Task ApproveAsync(
        ITeamRepository teams,
        IPlayerRepository players,
        OrganizationId organizationId,
        TeamId teamId,
        DateTime nowUtc,
        CancellationToken cancellationToken)
    {
        var team = await teams.GetByIdAsync(organizationId, teamId, cancellationToken);
        if (team is null)
            return;

        if (team.Status == TeamStatus.PendingApproval)
        {
            team.Approve(nowUtc);
            await WriteStatusAsync(teams, team, cancellationToken);
        }

        await PendingPlayerApprovals.ApproveAsync(players, organizationId, team.Members, nowUtc, cancellationToken);
    }

    /// <summary>Writes the team's status; a store refusal (the team is gone) is returned as its error.</summary>
    public static Task<Result> WriteStatusAsync(ITeamRepository teams, Team team, CancellationToken cancellationToken) =>
        PersistenceWrites.TryAsync(() => teams.SetStatusAsync(team, cancellationToken));
}
