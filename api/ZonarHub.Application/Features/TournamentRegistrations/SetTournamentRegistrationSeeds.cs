using MediatR;
using ZonarHub.Application.Abstractions;
using ZonarHub.Application.Features.TournamentDraws;
using ZonarHub.Domain.Common;
using ZonarHub.Domain.Organizations;
using ZonarHub.Domain.Registrations;
using ZonarHub.Domain.Users;

namespace ZonarHub.Application.Features.TournamentRegistrations;

/// <summary>Sets or clears the seed ranks of some of the tournament's confirmed registrations (<see cref="RegistrationSeeding"/>).</summary>
/// <param name="Seeds">The registrations whose seed changes; null or empty changes nothing.</param>
public sealed record SetTournamentRegistrationSeedsCommand(Guid TournamentId, IReadOnlyList<RegistrationSeedBody>? Seeds) : IRequest<Result>;

/// <remarks>
/// Tenant rule first; then <see cref="RegistrationSeeding.Apply"/> on the stored registrations, without writing:
/// 400 <see cref="RegistrationErrors.NotFoundInTournament"/>, <see cref="RegistrationErrors.SeedNotConfirmed"/>,
/// <see cref="RegistrationErrors.SeedOutOfRange"/>, <see cref="RegistrationErrors.SeedDuplicate"/>. The store applies the
/// same rules again on the rows it writes, so a status changed meanwhile is refused with the same errors.
/// </remarks>
public sealed class SetTournamentRegistrationSeedsHandler : IRequestHandler<SetTournamentRegistrationSeedsCommand, Result>
{
    private readonly TournamentDrawScope _scope;
    private readonly ITournamentRegistrationRepository _registrations;

    public SetTournamentRegistrationSeedsHandler(
        ICurrentUser currentUser,
        IUserRepository users,
        IOrganizationRepository organizations,
        ITournamentAdminRepository tournaments,
        ITournamentRegistrationRepository registrations)
    {
        _scope = new TournamentDrawScope(currentUser, users, organizations, tournaments);
        _registrations = registrations;
    }

    public async Task<Result> Handle(SetTournamentRegistrationSeedsCommand request, CancellationToken cancellationToken)
    {
        var tournament = await _scope.LoadTournamentAsync(request.TournamentId, cancellationToken);
        if (tournament.IsFailure)
            return Result.Failure(tournament.Error);

        var seeds = (request.Seeds ?? [])
            .Select(s => new RegistrationSeed(new TournamentRegistrationId(s.RegistrationId), s.SeedRank))
            .ToList();
        var stored = await _registrations.ListByTournamentAsync(request.TournamentId, null, cancellationToken);
        var changes = RegistrationSeeding.Apply(
            stored.Select(d => new RegistrationSeedState(d.Registration.Id, d.Registration.Status, d.Registration.SeedRank)).ToList(),
            seeds);
        if (changes.IsFailure)
            return Result.Failure(changes.Error);

        return changes.Value.Count == 0
            ? Result.Success()
            : await PersistenceWrites.TryAsync(() => _registrations.SetSeedRanksAsync(request.TournamentId, seeds, cancellationToken));
    }
}
