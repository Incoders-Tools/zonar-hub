using MediatR;
using ZonarHub.Application.Abstractions;
using ZonarHub.Application.Features.TournamentDraws;
using ZonarHub.Domain.Common;
using ZonarHub.Domain.Organizations;
using ZonarHub.Domain.Users;

namespace ZonarHub.Application.Features.TournamentRegistrations;

/// <summary>
/// Closes (<paramref name="Closed"/> true) or reopens the tournament's registrations. While closed, the public form
/// reports the window as <c>closed</c> and refuses codes and submissions whatever the dates; reopening restores the date
/// window. Idempotent.
/// </summary>
public sealed record SetTournamentRegistrationsClosedCommand(Guid TournamentId, bool Closed) : IRequest<Result>;

/// <remarks>
/// Tenant rule first (404 <c>tournaments.not_found</c>, 403 <c>tournaments.forbidden</c>). A tournament already in the
/// requested state is not written, so a repeated close keeps the first close time.
/// </remarks>
public sealed class SetTournamentRegistrationsClosedHandler : IRequestHandler<SetTournamentRegistrationsClosedCommand, Result>
{
    private readonly TournamentDrawScope _scope;
    private readonly ITournamentAdminRepository _tournaments;
    private readonly IClock _clock;

    public SetTournamentRegistrationsClosedHandler(
        ICurrentUser currentUser,
        IUserRepository users,
        IOrganizationRepository organizations,
        ITournamentAdminRepository tournaments,
        IClock clock)
    {
        _scope = new TournamentDrawScope(currentUser, users, organizations, tournaments);
        _tournaments = tournaments;
        _clock = clock;
    }

    public async Task<Result> Handle(SetTournamentRegistrationsClosedCommand request, CancellationToken cancellationToken)
    {
        var tournament = await _scope.LoadTournamentAsync(request.TournamentId, cancellationToken);
        if (tournament.IsFailure)
            return Result.Failure(tournament.Error);

        if (tournament.Value.RegistrationsClosed != request.Closed)
            await _tournaments.SetRegistrationsClosedAsync(request.TournamentId, request.Closed, _clock.UtcNow, cancellationToken);

        return Result.Success();
    }
}
