using ZonarHub.Domain.Scheduling;
using static ZonarHub.Tests.Domain.Scheduling.MatchSchedulerTests;

namespace ZonarHub.Tests.Domain.Scheduling;

/// <summary>Court slots of a tournament (S2) and the match duration range (S3).</summary>
public sealed class CourtSlotsTests
{
    private static readonly HashSet<Guid> Eligible = [CourtA, CourtB];

    [Fact]
    public void Validate_ValidSlots_AreOrderedByDateAndStart_KeepingTheGivenOrderOtherwise()
    {
        var result = CourtSlots.Validate(
            [
                Slot(CourtB, Day2, "09:00", "12:00"),
                Slot(CourtB, Day1, "09:00", "12:00"),
                Slot(CourtA, Day1, "09:00", "12:00"),
                Slot(CourtA, Day1, "12:00", "14:00"),
            ],
            Eligible,
            Day1,
            Day2);

        Assert.True(result.IsSuccess);
        Assert.Equal(
            [
                Slot(CourtB, Day1, "09:00", "12:00"),
                Slot(CourtA, Day1, "09:00", "12:00"),
                Slot(CourtA, Day1, "12:00", "14:00"),
                Slot(CourtB, Day2, "09:00", "12:00"),
            ],
            result.Value);
    }

    [Fact]
    public void Validate_NoSlots_IsAnEmptySet()
    {
        Assert.Empty(CourtSlots.Validate([], Eligible, Day1, Day2).Value);
    }

    public static TheoryData<string> Invalid => new()
    {
        "null", "court", "before", "after", "empty", "reversed", "overlap", "contained",
    };

    [Theory]
    [MemberData(nameof(Invalid))]
    public void Validate_SlotsTheTournamentCannotUse_FailWithInvalidSlots(string kind)
    {
        CourtSlot?[] slots = kind switch
        {
            "null" => [null],
            "court" => [Slot(Guid.NewGuid(), Day1, "09:00", "10:00")],
            "before" => [Slot(CourtA, Day1.AddDays(-1), "09:00", "10:00")],
            "after" => [Slot(CourtA, Day2.AddDays(1), "09:00", "10:00")],
            "empty" => [Slot(CourtA, Day1, "09:00", "09:00")],
            "reversed" => [Slot(CourtA, Day1, "10:00", "09:00")],
            "overlap" => [Slot(CourtA, Day1, "09:00", "11:00"), Slot(CourtA, Day1, "10:59", "12:00")],
            _ => [Slot(CourtA, Day1, "09:00", "13:00"), Slot(CourtA, Day1, "10:00", "11:00")],
        };

        var result = CourtSlots.Validate(slots, Eligible, Day1, Day2);

        Assert.Equal(ScheduleErrors.InvalidSlots, result.Error);
    }

    [Fact]
    public void Validate_SameTimesOnOtherCourtsOrDays_AreNoOverlap()
    {
        var result = CourtSlots.Validate(
            [Slot(CourtA, Day1, "09:00", "12:00"), Slot(CourtB, Day1, "09:00", "12:00"), Slot(CourtA, Day2, "09:00", "12:00")],
            Eligible,
            Day1,
            Day2);

        Assert.Equal(3, result.Value.Count);
    }

    [Fact]
    public void Validate_MoreThanTheMaximum_FailsWithInvalidSlots()
    {
        var slots = Enumerable.Range(0, CourtSlots.MaxSlots + 1)
            .Select(i => (CourtSlot?)new CourtSlot(CourtA, Day1, new TimeOnly(0, 0).AddMinutes(i), new TimeOnly(0, 0).AddMinutes(i + 1)))
            .ToList();

        Assert.Equal(ScheduleErrors.InvalidSlots, CourtSlots.Validate(slots, Eligible, Day1, Day1).Error);
        Assert.True(CourtSlots.Validate(slots.Take(CourtSlots.MaxSlots).ToList(), Eligible, Day1, Day1).IsSuccess);
    }

    [Theory]
    [InlineData(14, false)]
    [InlineData(15, true)]
    [InlineData(90, true)]
    [InlineData(300, true)]
    [InlineData(301, false)]
    public void MatchDuration_AcceptsFifteenToThreeHundredMinutes(int minutes, bool valid)
    {
        Assert.Equal(valid, MatchDuration.IsValid(minutes));
        Assert.Equal(90, MatchDuration.DefaultMinutes);
    }
}
