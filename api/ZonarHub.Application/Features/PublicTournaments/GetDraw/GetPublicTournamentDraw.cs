using MediatR;
using ZonarHub.Application.Abstractions;
using ZonarHub.Application.Features.PublicTournaments.GetSchedule;
using ZonarHub.Application.Features.TournamentDraws;
using ZonarHub.Domain.Common;

namespace ZonarHub.Application.Features.PublicTournaments.GetDraw;

/// <summary>The published draw of a showcase tournament, resolved with its results (public D7 shape).</summary>
public sealed record GetPublicTournamentDrawQuery(string Slug) : IRequest<Result<TournamentDrawResponse>>;

/// <summary>
/// Resolves the tournament through the showcase read (same filters as the public detail), then its published draw.
/// Malformed slugs are rejected without querying the store; a tournament outside the showcase is
/// <see cref="PublicTournamentErrors.NotFound"/>, one without a published draw <see cref="PublicTournamentErrors.DrawNotFound"/>.
/// Each match carries its <c>schedule</c> (date, start and court name) when it has one, else null.
/// </summary>
public sealed class GetPublicTournamentDrawHandler
    : IRequestHandler<GetPublicTournamentDrawQuery, Result<TournamentDrawResponse>>
{
    private readonly IPublicTournamentReadRepository _tournaments;
    private readonly ITournamentDrawRepository _draws;
    private readonly ITournamentScheduleRepository _schedules;
    private readonly ICourtRepository _courts;

    public GetPublicTournamentDrawHandler(
        IPublicTournamentReadRepository tournaments,
        ITournamentDrawRepository draws,
        ITournamentScheduleRepository schedules,
        ICourtRepository courts)
    {
        _tournaments = tournaments;
        _draws = draws;
        _schedules = schedules;
        _courts = courts;
    }

    public async Task<Result<TournamentDrawResponse>> Handle(
        GetPublicTournamentDrawQuery request,
        CancellationToken cancellationToken)
    {
        var loaded = await PublicDrawSchedule.LoadPublishedAsync(_tournaments, _draws, request.Slug, cancellationToken);
        if (loaded.IsFailure)
            return Result.Failure<TournamentDrawResponse>(loaded.Error);

        var (tournamentId, published) = loaded.Value;
        var results = TournamentDrawScope.CurrentResults(published.Structure, published.Results);
        var resolved = TournamentDrawScope.Resolve(published.Structure, results, published.Scoring);
        return Result.Success(TournamentDrawResponseMapper.ToResponse(
            resolved,
            TournamentDrawStatus.Published,
            published.PublishedAtUtc,
            published.Options,
            TournamentDrawAudience.Public,
            schedule: await PublicDrawSchedule.ByMatchAsync(_schedules, _courts, tournamentId, resolved, cancellationToken)));
    }
}
