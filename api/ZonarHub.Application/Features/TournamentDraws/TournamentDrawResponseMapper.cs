using System.Globalization;
using ZonarHub.Application.Abstractions;
using ZonarHub.Domain.Draws;
using ZonarHub.Domain.Draws.Results;

namespace ZonarHub.Application.Features.TournamentDraws;

/// <summary>
/// The single mapping from a resolved draw to the D7 JSON (<see cref="TournamentDrawResponse"/>), shared by the admin
/// endpoints and the public endpoint (<see cref="TournamentDrawAudience"/>).
/// </summary>
public static class TournamentDrawResponseMapper
{
    /// <summary>Phase and group id under which a round robin carries its standings (L7).</summary>
    public const string RoundRobinGroupId = "RR";

    /// <param name="resolved">Draw resolved with its results (<see cref="DrawProgression.Resolve"/>).</param>
    /// <param name="status">Stored status (a preview is a draft).</param>
    /// <param name="publishedAtUtc">Publication time, UTC.</param>
    /// <param name="options">Effective format options; scoring comes from <see cref="ResolvedDraw.Rules"/>.</param>
    /// <param name="audience">Public responses drop separation keys, conflicts and court ids (omitted from the JSON).</param>
    /// <param name="courtIds">Court id of each match result recorded on a court; written for the admin audience only.</param>
    /// <param name="schedule">Day, time and court of each scheduled match (public draw); other matches carry null.</param>
    public static TournamentDrawResponse ToResponse(
        ResolvedDraw resolved,
        TournamentDrawStatus status,
        DateTime? publishedAtUtc,
        DrawOptions? options,
        TournamentDrawAudience audience,
        IReadOnlyDictionary<string, Guid>? courtIds = null,
        IReadOnlyDictionary<string, DrawMatchScheduleResponse>? schedule = null)
    {
        ArgumentNullException.ThrowIfNull(resolved);

        var draw = resolved.Draw;
        var isAdmin = audience == TournamentDrawAudience.Admin;
        var resultCourtIds = isAdmin ? courtIds : null;

        return new TournamentDrawResponse(
            status.ToWireName(),
            draw.Format.ToWireName(),
            draw.ParticipationFormat.ToWireName(),
            draw.RandomizationMode.ToWireName(),
            draw.Seed.ToString(CultureInfo.InvariantCulture),
            publishedAtUtc,
            ToOptions(options, resolved.Rules),
            draw.Participants
                .Select(participant => new DrawParticipantResponse(
                    participant.Id,
                    participant.DisplayName,
                    participant.Members,
                    participant.SeedRank,
                    isAdmin ? participant.SeparationKey : null,
                    isAdmin ? participant.RegistrationId : null))
                .ToList(),
            draw.Phases.Select(phase => ToPhase(resolved, phase, resultCourtIds, schedule)).ToList(),
            resolved.Statistics.Select(row => ToStatisticsRow(row, resolved.Rules.Kind)).ToList(),
            isAdmin
                ? draw.SeparationConflicts
                    .Select(conflict => new DrawSeparationConflictResponse(
                        conflict.Key, conflict.ParticipantIds, conflict.Kind.ToWireName(), conflict.LocationId))
                    .ToList()
                : null);
    }

    private static DrawOptionsResponse ToOptions(DrawOptions? options, ScoringRules scoring) => new(
        options?.Knockout is { } knockout ? new KnockoutOptionsBody(knockout.ThirdPlaceMatch) : null,
        options?.RoundRobin is { } roundRobin ? new RoundRobinOptionsBody(roundRobin.Legs) : null,
        options?.Groups is { } groups
            ? new GroupStageOptionsBody(groups.GroupCount, groups.GroupSize, groups.QualifiersPerGroup)
            : null,
        new ScoringOptionsResponse(scoring.Kind.ToWireName(), scoring.BestOf, scoring.ThirdSetSuperTiebreak));

    private static DrawPhaseResponse ToPhase(
        ResolvedDraw resolved,
        Phase phase,
        IReadOnlyDictionary<string, Guid>? courtIds,
        IReadOnlyDictionary<string, DrawMatchScheduleResponse>? schedule)
    {
        // Resolve computes standings for every group and every round-robin phase, so the lookups always succeed.
        IReadOnlyList<DrawGroupResponse> groups = phase.Kind == PhaseKind.RoundRobin
            ? [ToGroup(
                RoundRobinGroupId,
                resolved.Draw.Participants.Select(participant => participant.Id).ToList(),
                resolved.FindStandings(phase.Id)!,
                resolved.Rules.Kind)]
            : phase.Groups
                .Select(group => ToGroup(group.Id, group.ParticipantIds, resolved.FindStandings(phase.Id, group.Id)!, resolved.Rules.Kind))
                .ToList();

        return new DrawPhaseResponse(
            phase.Id,
            phase.Kind.ToWireName(),
            groups,
            phase.Rounds
                .Select(round => new DrawRoundResponse(
                    round.Number,
                    round.Name,
                    round.RestingParticipantIds,
                    round.Matches.Select(match => ToMatch(resolved.FindMatch(match.Id)!, courtIds, schedule)).ToList()))
                .ToList());
    }

    private static DrawGroupResponse ToGroup(
        string id,
        IReadOnlyList<string> participantIds,
        Standings standings,
        ScoringKind kind) => new(
        id,
        participantIds,
        standings.Rows
            .Select(row =>
            {
                var goals = kind == ScoringKind.Goals;
                return new DrawStandingResponse(
                    row.ParticipantId,
                    row.Played,
                    row.Won,
                    row.Lost,
                    row.SetsFor,
                    row.SetsAgainst,
                    row.GamesFor,
                    row.GamesAgainst,
                    row.Position,
                    goals ? row.Drawn : null,
                    goals ? row.GoalsFor : null,
                    goals ? row.GoalsAgainst : null,
                    goals ? row.Points : null);
            })
            .ToList());

    /// <summary>A statistics row: the standing row without its position; goals fields for goals draws only.</summary>
    private static DrawStatisticsRowResponse ToStatisticsRow(StandingRow row, ScoringKind kind)
    {
        var goals = kind == ScoringKind.Goals;
        return new DrawStatisticsRowResponse(
            row.ParticipantId,
            row.Played,
            row.Won,
            row.Lost,
            row.SetsFor,
            row.SetsAgainst,
            row.GamesFor,
            row.GamesAgainst,
            goals ? row.Drawn : null,
            goals ? row.GoalsFor : null,
            goals ? row.GoalsAgainst : null,
            goals ? row.Points : null);
    }

    private static DrawMatchResponse ToMatch(
        ResolvedMatch resolved,
        IReadOnlyDictionary<string, Guid>? courtIds,
        IReadOnlyDictionary<string, DrawMatchScheduleResponse>? schedule)
    {
        var match = resolved.Match;
        return new DrawMatchResponse(
            match.Id,
            match.RoundNumber,
            match.Number,
            ToSlot(match.Home, resolved.HomeParticipantId),
            ToSlot(match.Away, resolved.AwayParticipantId),
            match.WinnerAdvancesTo,
            match.LoserAdvancesTo,
            resolved.Result is { } result
                ? ToResultResponse(result, courtIds is not null && courtIds.TryGetValue(match.Id, out var courtId) ? courtId : null)
                : null,
            schedule?.GetValueOrDefault(match.Id));
    }

    private static DrawSlotResponse ToSlot(Slot slot, string? resolvedParticipantId) => slot switch
    {
        ParticipantSlot participant => new DrawSlotResponse(
            DrawWireNames.SlotKinds.Participant, ParticipantId: participant.ParticipantId, ResolvedParticipantId: resolvedParticipantId),
        WinnerOfSlot winnerOf => new DrawSlotResponse(
            DrawWireNames.SlotKinds.WinnerOf, MatchId: winnerOf.MatchId, ResolvedParticipantId: resolvedParticipantId),
        LoserOfSlot loserOf => new DrawSlotResponse(
            DrawWireNames.SlotKinds.LoserOf, MatchId: loserOf.MatchId, ResolvedParticipantId: resolvedParticipantId),
        GroupPositionSlot position => new DrawSlotResponse(
            DrawWireNames.SlotKinds.GroupPosition,
            GroupId: position.GroupId,
            Rank: position.Rank,
            ResolvedParticipantId: resolvedParticipantId),
        _ => new DrawSlotResponse(DrawWireNames.SlotKinds.Bye),
    };

    /// <summary>The D7 shape of a stored result; <paramref name="courtId"/> is written for the admin audience only.</summary>
    public static DrawMatchResultResponse ToResultResponse(MatchResult result, Guid? courtId) => new(
        result.Status.ToWireName(),
        result.Sets
            .Select(set => new DrawSetScoreResponse(
                set.Home,
                set.Away,
                set.Tiebreak is { } tiebreak ? new TiebreakScoreBody(tiebreak.Home, tiebreak.Away) : null))
            .ToList(),
        result.WinnerSide?.ToWireName(),
        courtId,
        result.CourtName,
        result.ScheduledAtUtc,
        result.StartedAtUtc,
        result.FinishedAtUtc,
        result.Goals is { } goals ? new GoalScoreBody(goals.Home, goals.Away) : null,
        result.Penalties is { } penalties ? new GoalScoreBody(penalties.Home, penalties.Away) : null);
}
