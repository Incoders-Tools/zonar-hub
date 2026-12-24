using System.Globalization;
using System.Text;
using MediatR;
using ZonarHub.Application.Abstractions;
using ZonarHub.Application.Features.TournamentDraws;
using ZonarHub.Domain.Common;
using ZonarHub.Domain.Sports;

namespace ZonarHub.Application.Features.Integrations;

/// <summary>Tournaments of the key's organization; <paramref name="Status"/> <c>active</c> (default) or <c>all</c>.</summary>
public sealed record ListIntegrationTournamentsQuery(IntegrationCaller Caller, string? Status)
    : IRequest<Result<IntegrationTournamentListResponse>>;

/// <summary>
/// Playable matches of a tournament of the key's organization; <paramref name="Status"/> <c>pending</c>, <c>played</c>
/// or <c>all</c> (default), <paramref name="Participant"/> a text matched against pair and member names ignoring case
/// and accents.
/// </summary>
public sealed record ListIntegrationMatchesQuery(IntegrationCaller Caller, Guid TournamentId, string? Status, string? Participant)
    : IRequest<Result<IntegrationMatchListResponse>>;

/// <remarks>
/// Active tournaments are the active ones (<c>isActive</c>) not <c>finished</c> nor <c>cancelled</c>. Filters are
/// case-insensitive; any other value is <see cref="IntegrationErrors.InvalidStatusFilter"/>.
/// </remarks>
public sealed class ListIntegrationTournamentsHandler(
    ITournamentAdminRepository tournaments,
    ISportRepository sports,
    ITournamentModalityRepository modalities)
    : IRequestHandler<ListIntegrationTournamentsQuery, Result<IntegrationTournamentListResponse>>
{
    private static readonly HashSet<string> ClosedStatuses = new(StringComparer.Ordinal) { "finished", "cancelled" };

    public async Task<Result<IntegrationTournamentListResponse>> Handle(
        ListIntegrationTournamentsQuery request,
        CancellationToken cancellationToken)
    {
        var filter = request.Status?.Trim().ToLowerInvariant();
        if (filter is not (null or "" or "active" or "all"))
            return Result.Failure<IntegrationTournamentListResponse>(IntegrationErrors.InvalidStatusFilter);

        var rows = await tournaments.ListByOrganizationAsync(request.Caller.OrganizationId, cancellationToken);
        var selected = rows
            .Where(row => filter == "all" || (row.IsActive && (row.Status is null || !ClosedStatuses.Contains(row.Status))))
            .OrderBy(row => row.StartDate)
            .ThenBy(row => row.Name, StringComparer.Ordinal)
            .ToList();

        var sportKeys = (await sports.GetByIdsAsync(selected.Select(row => new SportId(row.SportId)).Distinct(), cancellationToken))
            .ToDictionary(sport => sport.Id.Value, sport => sport.Key);
        var modalityKeys = new Dictionary<Guid, string?>();
        foreach (var modalityId in selected.Select(row => row.ModalityId).OfType<Guid>().Distinct())
            modalityKeys[modalityId] = (await modalities.GetByIdAsync(modalityId, cancellationToken))?.Key;

        return Result.Success(new IntegrationTournamentListResponse(selected
            .Select(row => new IntegrationTournamentResponse(
                row.Id,
                row.Name,
                row.StartDate,
                row.EndDate,
                row.Status,
                sportKeys.GetValueOrDefault(row.SportId),
                row.ModalityId is { } modalityId ? modalityKeys[modalityId] : null))
            .ToList()));
    }
}

/// <remarks>
/// <see cref="IntegrationErrors.TournamentNotFound"/> for an unknown tournament or one of another organization,
/// <c>draws.not_found</c> when it has no draw (draft or published). Filters as on <see cref="ListIntegrationMatchesQuery"/>.
/// </remarks>
public sealed class ListIntegrationMatchesHandler(ITournamentAdminRepository tournaments, ITournamentDrawRepository draws)
    : IRequestHandler<ListIntegrationMatchesQuery, Result<IntegrationMatchListResponse>>
{
    public async Task<Result<IntegrationMatchListResponse>> Handle(
        ListIntegrationMatchesQuery request,
        CancellationToken cancellationToken)
    {
        var filter = request.Status?.Trim().ToLowerInvariant();
        if (filter is not (null or "" or "all" or IntegrationMatches.Pending or IntegrationMatches.Played))
            return Result.Failure<IntegrationMatchListResponse>(IntegrationErrors.InvalidStatusFilter);

        var tournament = await IntegrationMatches.LoadTournamentAsync(tournaments, request.Caller, request.TournamentId, cancellationToken);
        if (tournament is null)
            return Result.Failure<IntegrationMatchListResponse>(IntegrationErrors.TournamentNotFound);

        var snapshot = await draws.GetByTournamentIdAsync(tournament.Id, cancellationToken);
        if (snapshot is null)
            return Result.Failure<IntegrationMatchListResponse>(TournamentDrawErrors.NotFound);

        var draw = TournamentDrawScope.ToAdminResponse(snapshot.Draw, snapshot.Results);
        var needle = IntegrationMatches.Fold(request.Participant);
        var members = draw.Participants.ToDictionary(
            participant => participant.Id,
            participant => participant.Members.Append(participant.DisplayName).Select(IntegrationMatches.Fold).ToList());

        var items = IntegrationMatches.Playable(draw)
            .Where(entry => filter is null or "" or "all" || entry.Match.Status == filter)
            .Where(entry => string.IsNullOrEmpty(needle)
                || entry.ParticipantIds.Any(id => members[id].Any(name => name!.Contains(needle, StringComparison.Ordinal))))
            .Select(entry => entry.Match)
            .ToList();
        return Result.Success(new IntegrationMatchListResponse(items));
    }
}

/// <summary>Shared steps of the integration use cases: the organization rule and the match projection of a draw.</summary>
internal static class IntegrationMatches
{
    public const string Pending = "pending";
    public const string Played = "played";

    private static readonly HashSet<string> DecidedStatuses = new(StringComparer.Ordinal) { "completed", "walkover", "retired" };

    /// <summary>The tournament when it belongs to the caller's organization; null otherwise (never told apart).</summary>
    public static async Task<TournamentAdminDto?> LoadTournamentAsync(
        ITournamentAdminRepository tournaments,
        IntegrationCaller caller,
        Guid tournamentId,
        CancellationToken cancellationToken)
    {
        var tournament = await tournaments.GetByIdAsync(tournamentId, cancellationToken);
        return tournament is not null && tournament.OrganizationId == caller.OrganizationId ? tournament : null;
    }

    /// <summary>Every non-bye match of the admin draw in draw order, with the ids of its known participants.</summary>
    public static IEnumerable<(IntegrationMatchResponse Match, IReadOnlyList<string> ParticipantIds)> Playable(TournamentDrawResponse draw)
    {
        var participants = draw.Participants.ToDictionary(participant => participant.Id);
        var roundOrder = 0;
        foreach (var round in draw.Phases.SelectMany(phase => phase.Rounds))
        {
            roundOrder++;
            foreach (var match in round.Matches)
            {
                if (match.Home.Kind == DrawWireNames.SlotKinds.Bye || match.Away.Kind == DrawWireNames.SlotKinds.Bye)
                    continue;

                var sides = new[] { ("home", match.Home.ResolvedParticipantId), ("away", match.Away.ResolvedParticipantId) }
                    .Where(side => side.Item2 is not null)
                    .ToList();
                var status = match.Result is { } result && DecidedStatuses.Contains(result.Status) ? Played : Pending;
                yield return (
                    new IntegrationMatchResponse(
                        match.Id,
                        round.Name,
                        roundOrder,
                        match.Number,
                        sides.Select(side => new IntegrationMatchParticipantResponse(
                                side.Item1, participants[side.Item2!].DisplayName, participants[side.Item2!].SeedRank))
                            .ToList(),
                        status,
                        match.Result),
                    sides.Select(side => side.Item2!).ToList());
            }
        }
    }

    /// <summary>Lowercase text without diacritics (<c>José</c> → <c>jose</c>), trimmed; null for blank input.</summary>
    public static string? Fold(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        var decomposed = value.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var folded = new StringBuilder(decomposed.Length);
        foreach (var character in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(character) != UnicodeCategory.NonSpacingMark)
                folded.Append(character);
        }

        return folded.ToString().Normalize(NormalizationForm.FormC);
    }
}
