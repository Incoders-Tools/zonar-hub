using ZonarHub.Domain.Draws;
using ZonarHub.Domain.Draws.Results;

namespace ZonarHub.Domain.Scheduling;

/// <summary>Turns a resolved draw into the <see cref="MatchScheduler"/> input.</summary>
public static class DrawSchedule
{
    /// <summary>
    /// The playable matches of the draw in playing order (phase, round, match number); byes are never scheduled.
    /// Feeders, in playing order: the match behind a <see cref="WinnerOfSlot"/> or <see cref="LoserOfSlot"/>; every match
    /// of the group behind a <see cref="GroupPositionSlot"/>; and in a round robin or group stage, each participant's
    /// previous match of the phase (matchday order). Participants are those resolved so far
    /// (<see cref="ResolvedMatch.HomeParticipantId"/>, <see cref="ResolvedMatch.AwayParticipantId"/>).
    /// </summary>
    public static IReadOnlyList<SchedulableMatch> Matches(ResolvedDraw resolved)
    {
        ArgumentNullException.ThrowIfNull(resolved);

        var playable = resolved.Draw.Phases
            .SelectMany(phase => phase.Rounds.SelectMany(round => round.Matches).Select(match => (Phase: phase, Match: match)))
            .Where(item => !item.Match.IsBye)
            .ToList();
        var order = playable
            .Select((item, index) => (item.Match.Id, Index: index))
            .ToDictionary(item => item.Id, item => item.Index, StringComparer.Ordinal);
        var groups = resolved.Draw.Phases
            .SelectMany(phase => phase.Groups)
            .ToDictionary(group => group.Id, StringComparer.Ordinal);

        var lastMatchOf = new Dictionary<(string Phase, string Participant), string>();
        var matches = new List<SchedulableMatch>(playable.Count);
        foreach (var (phase, match) in playable)
        {
            var feeders = new List<string>();
            foreach (var slot in new[] { match.Home, match.Away })
            {
                switch (slot)
                {
                    case WinnerOfSlot winnerOf:
                        feeders.Add(winnerOf.MatchId);
                        break;
                    case LoserOfSlot loserOf:
                        feeders.Add(loserOf.MatchId);
                        break;
                    case GroupPositionSlot position when groups.TryGetValue(position.GroupId, out var group):
                        feeders.AddRange(group.Matches.Where(groupMatch => !groupMatch.IsBye).Select(groupMatch => groupMatch.Id));
                        break;
                    case ParticipantSlot participant when phase.Kind != PhaseKind.Knockout:
                        if (lastMatchOf.TryGetValue((phase.Id, participant.ParticipantId), out var previous))
                            feeders.Add(previous);
                        lastMatchOf[(phase.Id, participant.ParticipantId)] = match.Id;
                        break;
                }
            }

            var resolvedMatch = resolved.FindMatch(match.Id);
            var participants = new[] { resolvedMatch?.HomeParticipantId, resolvedMatch?.AwayParticipantId }
                .OfType<string>()
                .Distinct(StringComparer.Ordinal)
                .ToList();

            matches.Add(new SchedulableMatch(
                match.Id,
                feeders
                    .Where(order.ContainsKey)
                    .Distinct(StringComparer.Ordinal)
                    .OrderBy(feeder => order[feeder])
                    .ToList(),
                participants));
        }

        return matches;
    }
}
