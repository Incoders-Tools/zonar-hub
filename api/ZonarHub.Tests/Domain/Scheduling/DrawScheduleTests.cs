using ZonarHub.Domain.Draws;
using ZonarHub.Domain.Draws.Results;
using ZonarHub.Domain.Scheduling;
using ZonarHub.Tests.Domain.Draws;

namespace ZonarHub.Tests.Domain.Scheduling;

/// <summary>
/// The playable matches of a draw as scheduler input: byes skipped, playing order, the matches feeding each one
/// (knockout winners and losers, whole groups for group positions, a participant's previous matchday) and the
/// participants known so far.
/// </summary>
public sealed class DrawScheduleTests
{
    [Fact]
    public void Matches_Knockout_SkipsByes_AndFeedsEachRoundFromThePreviousOne()
    {
        var draw = DrawTestData.Generate(DrawTestData.SingleElimination(DrawTestData.Participants(3, i => i)));

        var matches = DrawSchedule.Matches(Resolve(draw));

        var bye = draw.Phases.Single().Matches.Single(match => match.IsBye);
        Assert.DoesNotContain(matches, match => match.MatchId == bye.Id);
        Assert.Equal(["KO-R1-M2", "KO-R2-M1"], matches.Select(match => match.MatchId));
        Assert.Empty(matches[0].FeederMatchIds);
        var played = draw.Phases.Single().Rounds[0].Matches.Single(match => match.Id == "KO-R1-M2");
        Assert.Equal(Participants(played), matches[0].ParticipantIds);
        // The bye advanced the top seed into the final; the other side waits for KO-R1-M2.
        Assert.Equal(["KO-R1-M2"], matches[1].FeederMatchIds);
        Assert.Equal(["p1"], matches[1].ParticipantIds);
    }

    [Fact]
    public void Matches_ThirdPlaceMatch_IsFedByBothSemifinals()
    {
        var draw = DrawTestData.Generate(DrawTestData.SingleElimination(DrawTestData.Participants(4, i => i), thirdPlaceMatch: true));

        var third = DrawSchedule.Matches(Resolve(draw)).Single(match => match.MatchId == "KO-R2-M2");

        Assert.Equal(["KO-R1-M1", "KO-R1-M2"], third.FeederMatchIds);
        Assert.Empty(third.ParticipantIds);
    }

    [Fact]
    public void Matches_RecordedResults_ResolveTheParticipantsOfTheNextRound()
    {
        var draw = DrawTestData.Generate(DrawTestData.SingleElimination(DrawTestData.Participants(4, i => i)));
        var semifinal = draw.Phases.Single().Rounds[0].Matches[0];
        var result = new MatchResult(
            semifinal.Id, MatchStatus.Walkover, [], MatchSide.Home);

        var final = DrawSchedule.Matches(Resolve(draw, result)).Single(match => match.MatchId == "KO-R2-M1");

        Assert.Equal([((ParticipantSlot)semifinal.Home).ParticipantId], final.ParticipantIds);
    }

    [Fact]
    public void Matches_RoundRobin_FeedsEachMatchFromItsParticipantsPreviousMatches()
    {
        var draw = DrawTestData.Generate(DrawTestData.RoundRobin(DrawTestData.Participants(4)));
        var phase = draw.Phases.Single();

        var matches = DrawSchedule.Matches(Resolve(draw));

        Assert.Equal(phase.Matches.Select(match => match.Id), matches.Select(match => match.MatchId));
        Assert.All(matches.Take(2), match => Assert.Empty(match.FeederMatchIds));
        foreach (var match in matches.Skip(2))
        {
            var previous = phase.Rounds[MatchRound(phase, match.MatchId) - 2].Matches
                .Where(candidate => Participants(candidate).Intersect(match.ParticipantIds).Any())
                .Select(candidate => candidate.Id)
                .ToList();
            Assert.Equal(previous, match.FeederMatchIds);
            Assert.Equal(2, match.ParticipantIds.Count);
        }
    }

    [Fact]
    public void Matches_GroupsThenKnockout_TheKnockoutWaitsForEveryMatchOfItsGroups()
    {
        var draw = DrawTestData.Generate(DrawTestData.Groups(DrawTestData.Participants(6), groupCount: 2, qualifiers: 2));
        var groups = draw.Phases[0].Groups;

        var matches = DrawSchedule.Matches(Resolve(draw));

        var semifinal = matches.Single(match => match.MatchId == "KO-R1-M1");
        Assert.Equal(groups[0].Matches.Concat(groups[1].Matches).Select(match => match.Id).Order(StringComparer.Ordinal),
            semifinal.FeederMatchIds.Order(StringComparer.Ordinal));
        Assert.Empty(semifinal.ParticipantIds);
        Assert.Equal(["KO-R1-M1", "KO-R1-M2"], matches.Single(match => match.MatchId == "KO-R2-M1").FeederMatchIds);

        // A group of three: matchday 2 only waits for the matchday-1 match of the participant who played it.
        var groupA = groups[0];
        var second = matches.Single(match => match.MatchId == groupA.Rounds[1].Matches[0].Id);
        Assert.Equal([groupA.Rounds[0].Matches[0].Id], second.FeederMatchIds);
        Assert.Equal(groups.Sum(group => group.Matches.Count()) + 3, matches.Count);
    }

    private static ResolvedDraw Resolve(Draw draw, params MatchResult[] results)
    {
        var resolved = DrawProgression.Resolve(draw, results, ScoringRules.Default);
        Assert.True(resolved.IsSuccess);
        return resolved.Value;
    }

    private static int MatchRound(Phase phase, string matchId) =>
        phase.Rounds.Single(round => round.Matches.Any(match => match.Id == matchId)).Number;

    private static IEnumerable<string> Participants(Match match) =>
        new[] { match.Home, match.Away }.OfType<ParticipantSlot>().Select(slot => slot.ParticipantId);
}
