using MediatR;
using ZonarHub.Application.Abstractions;
using ZonarHub.Application.Features.AdminTournaments;
using ZonarHub.Domain.Common;
using ZonarHub.Domain.Organizations;
using ZonarHub.Domain.Players;
using ZonarHub.Domain.Registrations;
using ZonarHub.Domain.Users;

namespace ZonarHub.Application.Features.Players;

/// <summary>Approves a player pending approval (or a rejected one): it becomes <c>active</c> (S2 of registration-experience).</summary>
public sealed record ApprovePlayerCommand(Guid OrganizationId, Guid PlayerId) : IRequest<Result>;

/// <summary>
/// Rejects a player pending approval: it becomes <c>rejected</c> and its registrations still waiting for the organizer
/// (<c>pending</c> or <c>waitlisted</c>, in any tournament of the organization) are cancelled.
/// </summary>
public sealed record RejectPlayerCommand(Guid OrganizationId, Guid PlayerId) : IRequest<Result>;

/// <remarks>
/// Tenant rule (<see cref="AdminTournamentErrors.Forbidden"/>), then <see cref="PlayerErrors.NotFound"/> for an unknown id
/// or a player of another organization. An approved player is left as it is (nothing written).
/// </remarks>
public sealed class ApprovePlayerHandler : IRequestHandler<ApprovePlayerCommand, Result>
{
    private readonly TournamentOrganizationAccess _access;
    private readonly IPlayerRepository _players;
    private readonly IClock _clock;

    public ApprovePlayerHandler(
        ICurrentUser currentUser,
        IUserRepository users,
        IOrganizationRepository organizations,
        IPlayerRepository players,
        IClock clock)
    {
        _access = new TournamentOrganizationAccess(currentUser, users, organizations);
        _players = players;
        _clock = clock;
    }

    public async Task<Result> Handle(ApprovePlayerCommand request, CancellationToken cancellationToken)
    {
        if (!await _access.CanAccessAsync(request.OrganizationId, cancellationToken))
            return Result.Failure(AdminTournamentErrors.Forbidden);

        var player = await _players.GetByIdAsync(new OrganizationId(request.OrganizationId), new PlayerId(request.PlayerId), cancellationToken);
        if (player is null)
            return Result.Failure(PlayerErrors.NotFound);

        if (player.Status == PlayerStatus.Active)
            return Result.Success();

        player.Approve(_clock.UtcNow);
        return await PendingPlayerApprovals.WriteStatusAsync(_players, player, cancellationToken);
    }
}

/// <remarks>
/// Tenant rule and <see cref="PlayerErrors.NotFound"/> as in <see cref="ApprovePlayerHandler"/>; an approved player is
/// <see cref="PlayerErrors.InvalidStatusTransition"/> and a rejected one is left as it is, both without writing. The open
/// registrations are cancelled before the player is marked rejected, so a refused cancellation leaves the player pending and
/// the request can be repeated. A registration changed meanwhile is read again once and cancelled while still open.
/// </remarks>
public sealed class RejectPlayerHandler : IRequestHandler<RejectPlayerCommand, Result>
{
    /// <summary>The registrations a rejection cancels: those still waiting for the organizer.</summary>
    internal static readonly RegistrationStatus[] OpenStatuses = [RegistrationStatus.Pending, RegistrationStatus.Waitlisted];

    private readonly TournamentOrganizationAccess _access;
    private readonly IPlayerRepository _players;
    private readonly ITournamentRegistrationRepository _registrations;
    private readonly IClock _clock;

    public RejectPlayerHandler(
        ICurrentUser currentUser,
        IUserRepository users,
        IOrganizationRepository organizations,
        IPlayerRepository players,
        ITournamentRegistrationRepository registrations,
        IClock clock)
    {
        _access = new TournamentOrganizationAccess(currentUser, users, organizations);
        _players = players;
        _registrations = registrations;
        _clock = clock;
    }

    public async Task<Result> Handle(RejectPlayerCommand request, CancellationToken cancellationToken)
    {
        if (!await _access.CanAccessAsync(request.OrganizationId, cancellationToken))
            return Result.Failure(AdminTournamentErrors.Forbidden);

        var player = await _players.GetByIdAsync(new OrganizationId(request.OrganizationId), new PlayerId(request.PlayerId), cancellationToken);
        if (player is null)
            return Result.Failure(PlayerErrors.NotFound);

        if (player.Status == PlayerStatus.Rejected)
            return Result.Success();

        var rejected = player.Reject(_clock.UtcNow);
        if (rejected.IsFailure)
            return rejected;

        foreach (var registration in await _registrations.ListByPlayerAsync(request.OrganizationId, player.Id, OpenStatuses, cancellationToken))
        {
            var cancelled = await CancelAsync(registration, cancellationToken);
            if (cancelled.IsFailure)
                return cancelled;
        }

        return await PendingPlayerApprovals.WriteStatusAsync(_players, player, cancellationToken);
    }

    private async Task<Result> CancelAsync(TournamentRegistrationDetails registration, CancellationToken cancellationToken)
    {
        var written = await CancelAtAsync(registration.Version, cancellationToken);
        if (written.IsSuccess || written.Error != RegistrationErrors.ConcurrentModification)
            return written;

        var current = await _registrations.GetAsync(registration.Registration.TournamentId.Value, registration.Registration.Id, cancellationToken);
        return current is not null && OpenStatuses.Contains(current.Registration.Status)
            ? await CancelAtAsync(current.Version, cancellationToken)
            : Result.Success();
    }

    private Task<Result> CancelAtAsync(TournamentRegistrationVersion version, CancellationToken cancellationToken) =>
        PersistenceWrites.TryAsync(() => (Task)_registrations.TransitionAsync(version, RegistrationStatus.Cancelled, cancellationToken));
}

/// <summary>
/// The approval a confirmation implies (S2 of registration-experience): confirming a registration approves its players that
/// are pending approval. Shared by the backoffice create and the confirm transition.
/// </summary>
internal static class PendingPlayerApprovals
{
    /// <summary>
    /// Approves the organization's players among <paramref name="playerIds"/> that are pending approval; the others are not
    /// written. A player the store no longer has is skipped.
    /// </summary>
    public static async Task ApproveAsync(
        IPlayerRepository players,
        OrganizationId organizationId,
        IReadOnlyCollection<PlayerId> playerIds,
        DateTime nowUtc,
        CancellationToken cancellationToken)
    {
        foreach (var player in await players.GetByIdsAsync(organizationId, playerIds, cancellationToken))
        {
            if (player.Status != PlayerStatus.PendingApproval)
                continue;

            player.Approve(nowUtc);
            await WriteStatusAsync(players, player, cancellationToken);
        }
    }

    /// <summary>Writes the player's status; a store refusal (the player is gone) is returned as its error.</summary>
    public static Task<Result> WriteStatusAsync(IPlayerRepository players, Player player, CancellationToken cancellationToken) =>
        PersistenceWrites.TryAsync(() => players.SetStatusAsync(player, cancellationToken));
}
