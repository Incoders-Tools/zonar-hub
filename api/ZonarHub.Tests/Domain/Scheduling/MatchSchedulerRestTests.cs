using ZonarHub.Domain.Draws.Results;
using ZonarHub.Domain.Scheduling;
using ZonarHub.Tests.Domain.Draws;
using static ZonarHub.Tests.Domain.Scheduling.MatchSchedulerTests;

namespace ZonarHub.Tests.Domain.Scheduling;

/// <summary>S3: rest between matches is a preference and never costs a placement.</summary>
public sealed class MatchSchedulerRestTests
{
    [Fact]
    public void ZoneOfThree_OnOneTightSlot_PlaysBackToBack()
    {
        var result = MatchScheduler.Schedule(new(
            [Match("G1", [], "p1", "p2"), Match("G2", ["G1"], "p1", "p3"), Match("G3", ["G1", "G2"], "p2", "p3")],
            [Slot(CourtA, Day1, "09:00", "12:00")], 60));

        Assert.Equal(["G1 A 03-06 09:00-10:00", "G2 A 03-06 10:00-11:00", "G3 A 03-06 11:00-12:00"], Describe(result.Entries));
        Assert.Empty(result.Unplaced);
    }

    [Fact]
    public void RoundRobinOfThree_OnOneThreeHourSlot_PlacesEveryMatch()
    {
        var draw = DrawTestData.Generate(DrawTestData.RoundRobin(DrawTestData.Participants(3)));
        var resolved = DrawProgression.Resolve(draw, [], ScoringRules.Default).Value;

        var result = MatchScheduler.Schedule(new(DrawSchedule.Matches(resolved), [Slot(CourtA, Day1, "18:00", "21:00")], 60));

        Assert.Empty(result.Unplaced);
        Assert.Equal(3, result.Entries.Count);
    }

    [Fact]
    public void Rest_IsKept_WhenItCostsNoPlacement()
    {
        var result = MatchScheduler.Schedule(new(
            [Match("G1", [], "p1", "p2"), Match("G2", ["G1"], "p1", "p3")],
            [Slot(CourtA, Day1, "09:00", "13:00")], 60));

        Assert.Equal(["G1 A 03-06 09:00-10:00", "G2 A 03-06 11:00-12:00"], Describe(result.Entries));
        Assert.Empty(result.Unplaced);
    }
}
