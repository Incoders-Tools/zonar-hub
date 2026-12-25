using MediatR;
using ZonarHub.Application.Abstractions;
using ZonarHub.Application.Features.TournamentDraws;
using ZonarHub.Application.Features.TournamentSchedules;
using ZonarHub.Domain.Common;
using ZonarHub.Domain.Courts;
using ZonarHub.Domain.Draws.Results;
using ZonarHub.Domain.Scheduling;

namespace ZonarHub.Application.Features.PublicTournaments.GetSchedule;

/// <summary>The schedule of a showcase tournament's published draw (S5: "día, hora y cancha").</summary>
public sealed record GetPublicTournamentScheduleQuery(string Slug) : IRequest<Result<PublicTournamentScheduleResponse>>;

/// <summary>The scheduled matches of a published draw, ordered by date, start, then court name.</summary>
public sealed record PublicTournamentScheduleResponse(IReadOnlyList<PublicScheduledMatchResponse> Items);

/// <summary>A scheduled match of the public schedule.</summary>
/// <param name="MatchId">Draw-local match id (as in the public draw).</param>
/// <param name="RoundName">Localization key of the match's round (<c>final</c>, <c>semifinal</c>, <c>matchday</c>, ...).</param>
/// <param name="Date">Tournament-local day, <c>YYYY-MM-DD</c>.</param>
/// <param name="Start">Tournament-local start, <c>HH:mm</c>.</param>
/// <param name="CourtName">Current name of the court.</param>
/// <param name="Participants">Display names of the participants known so far, home first (as in the public draw).</param>
/// <param name="Result">The public result of the match; null while none was recorded.</param>
public sealed record PublicScheduledMatchResponse(
    string MatchId,
    string RoundName,
    string Date,
    string Start,
    string CourtName,
    IReadOnlyList<string> Participants,
    DrawMatchResultResponse? Result);

/// <summary>
/// Resolves the tournament and its published draw exactly like the public draw
/// (<see cref="PublicTournamentErrors.NotFound"/>, then <see cref="PublicTournamentErrors.DrawNotFound"/>), then lists
/// its schedule entries of playable matches whose court still exists. Names come from the published draw's
/// participants, the same public data as the public draw; no court, registration or owner ids leave the API.
/// </summary>
public sealed class GetPublicTournamentScheduleHandler(
    IPublicTournamentReadRepository tournaments,
    ITournamentDrawRepository draws,
    ITournamentScheduleRepository schedules,
    ICourtRepository courts)
    : IRequestHandler<GetPublicTournamentScheduleQuery, Result<PublicTournamentScheduleResponse>>
{
    public async Task<Result<PublicTournamentScheduleResponse>> Handle(
        GetPublicTournamentScheduleQuery request,
        CancellationToken cancellationToken)
    {
        var published = await PublicDrawSchedule.LoadPublishedAsync(tournaments, draws, request.Slug, cancellationToken);
        if (published.IsFailure)
            return Result.Failure<PublicTournamentScheduleResponse>(published.Error);

        var (tournamentId, draw) = published.Value;
        var resolved = TournamentDrawScope.Resolve(
            draw.Structure, TournamentDrawScope.CurrentResults(draw.Structure, draw.Results), draw.Scoring);
        var placed = await PublicDrawSchedule.ScheduledAsync(schedules, courts, tournamentId, resolved, cancellationToken);
        var names = draw.Structure.Participants.ToDictionary(participant => participant.Id, participant => participant.DisplayName, StringComparer.Ordinal);
        var rounds = draw.Structure.Phases
            .SelectMany(phase => phase.Rounds)
            .SelectMany(round => round.Matches.Select(match => (match.Id, round.Name)))
            .ToDictionary(item => item.Id, item => item.Name, StringComparer.Ordinal);

        var items = placed
            .OrderBy(item => item.Entry.Date)
            .ThenBy(item => item.Entry.Start)
            .ThenBy(item => item.CourtName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(item => item.Entry.MatchId, StringComparer.Ordinal)
            .Select(item =>
            {
                var match = resolved.FindMatch(item.Entry.MatchId)!;
                return new PublicScheduledMatchResponse(
                    item.Entry.MatchId,
                    rounds[item.Entry.MatchId],
                    TournamentScheduleWire.Date(item.Entry.Date),
                    TournamentScheduleWire.Time(item.Entry.Start),
                    item.CourtName,
                    new[] { match.HomeParticipantId, match.AwayParticipantId }
                        .OfType<string>()
                        .Select(id => names[id])
                        .ToList(),
                    match.Result is { } result ? TournamentDrawResponseMapper.ToResultResponse(result, courtId: null) : null);
            })
            .ToList();

        return Result.Success(new PublicTournamentScheduleResponse(items));
    }
}

/// <summary>Shared reads of the public draw and the public schedule.</summary>
internal static class PublicDrawSchedule
{
    /// <summary>
    /// The showcase tournament's id and published draw: malformed slugs are rejected without querying the store; a
    /// tournament outside the showcase is <see cref="PublicTournamentErrors.NotFound"/>, one without a published draw
    /// <see cref="PublicTournamentErrors.DrawNotFound"/>.
    /// </summary>
    public static async Task<Result<(Guid TournamentId, PublishedTournamentDraw Draw)>> LoadPublishedAsync(
        IPublicTournamentReadRepository tournaments,
        ITournamentDrawRepository draws,
        string slug,
        CancellationToken cancellationToken)
    {
        if (!PublicTournamentSlugFormat.IsWellFormed(slug))
            return Result.Failure<(Guid, PublishedTournamentDraw)>(PublicTournamentErrors.NotFound);

        var tournament = await tournaments.GetBySlugAsync(slug, cancellationToken);
        if (tournament is null)
            return Result.Failure<(Guid, PublishedTournamentDraw)>(PublicTournamentErrors.NotFound);

        var published = await draws.GetPublishedByTournamentIdAsync(tournament.Id, cancellationToken);
        return published is null
            ? Result.Failure<(Guid, PublishedTournamentDraw)>(PublicTournamentErrors.DrawNotFound)
            : Result.Success((tournament.Id, published));
    }

    /// <summary>The stored entries of the draw's playable matches with their court's current name (unknown courts skipped).</summary>
    public static async Task<IReadOnlyList<(ScheduledMatch Entry, string CourtName)>> ScheduledAsync(
        ITournamentScheduleRepository schedules,
        ICourtRepository courts,
        Guid tournamentId,
        ResolvedDraw resolved,
        CancellationToken cancellationToken)
    {
        var entries = await schedules.ListEntriesAsync(tournamentId, cancellationToken);
        var playable = entries
            .Where(entry => resolved.FindMatch(entry.MatchId) is { IsBye: false })
            .ToList();

        var names = new Dictionary<Guid, string>();
        foreach (var courtId in playable.Select(entry => entry.CourtId).Distinct())
        {
            if (await courts.GetByIdAsync(new CourtId(courtId), cancellationToken) is { } court)
                names[courtId] = court.Name;
        }

        return playable
            .Where(entry => names.ContainsKey(entry.CourtId))
            .Select(entry => (entry, names[entry.CourtId]))
            .ToList();
    }

    /// <summary>The public <c>schedule</c> of each scheduled match of the draw.</summary>
    public static async Task<IReadOnlyDictionary<string, DrawMatchScheduleResponse>> ByMatchAsync(
        ITournamentScheduleRepository schedules,
        ICourtRepository courts,
        Guid tournamentId,
        ResolvedDraw resolved,
        CancellationToken cancellationToken) =>
        (await ScheduledAsync(schedules, courts, tournamentId, resolved, cancellationToken))
            .ToDictionary(
                item => item.Entry.MatchId,
                item => new DrawMatchScheduleResponse(
                    TournamentScheduleWire.Date(item.Entry.Date), TournamentScheduleWire.Time(item.Entry.Start), item.CourtName),
                StringComparer.Ordinal);
}
