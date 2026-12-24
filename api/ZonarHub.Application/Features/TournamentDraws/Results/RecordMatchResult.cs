using MediatR;
using ZonarHub.Application.Abstractions;
using ZonarHub.Domain.Common;

namespace ZonarHub.Application.Features.TournamentDraws.Results;

/// <summary>Records, replaces or clears the result of one match of the tournament's draw (D3, D4).</summary>
public sealed record RecordMatchResultCommand(Guid TournamentId, string MatchId, MatchResultBody Body)
    : IRequest<Result<TournamentDrawResponse>>;

/// <remarks>
/// Applies the tournament tenant rule, then records the result through <see cref="MatchResultRecorder"/> (the rules and
/// errors documented there) with origin <c>admin</c> and the calling user, and returns the draw re-resolved.
/// </remarks>
public sealed class RecordMatchResultHandler
    : IRequestHandler<RecordMatchResultCommand, Result<TournamentDrawResponse>>
{
    private readonly ICurrentUser _currentUser;
    private readonly TournamentDrawScope _scope;
    private readonly MatchResultRecorder _recorder;

    public RecordMatchResultHandler(
        ICurrentUser currentUser,
        IUserRepository users,
        IOrganizationRepository organizations,
        ITournamentAdminRepository tournaments,
        ITournamentDrawRepository draws,
        ICourtRepository courts,
        IComplexRepository complexes)
    {
        _currentUser = currentUser;
        _scope = new TournamentDrawScope(currentUser, users, organizations, tournaments);
        _recorder = new MatchResultRecorder(draws, courts, complexes);
    }

    public async Task<Result<TournamentDrawResponse>> Handle(
        RecordMatchResultCommand request,
        CancellationToken cancellationToken)
    {
        var tournament = await _scope.LoadTournamentAsync(request.TournamentId, cancellationToken);
        if (tournament.IsFailure)
            return Result.Failure<TournamentDrawResponse>(tournament.Error);

        var recorded = await _recorder.RecordAsync(
            tournament.Value,
            request.MatchId,
            request.Body,
            MatchResultOrigin.Admin(_currentUser.UserId),
            cancellationToken);
        return recorded.IsFailure
            ? Result.Failure<TournamentDrawResponse>(recorded.Error)
            : Result.Success(TournamentDrawScope.ToAdminResponse(recorded.Value.Draw, recorded.Value.Results));
    }
}
