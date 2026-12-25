using System.Globalization;
using ZonarHub.Domain.Registrations;
using ZonarHub.Domain.Scheduling;

namespace ZonarHub.Tests.Domain.Scheduling;

/// <summary>
/// The deterministic scheduling engine (S3 of <c>match-scheduling.md</c>): round order, earliest free court slot,
/// participant availability, soft rest between a participant's matches, locked entries and the unplaced reasons.
/// </summary>
public sealed class MatchSchedulerTests
{
    internal static readonly Guid CourtA = Guid.Parse("00000000-0000-0000-0000-00000000000a");
    internal static readonly Guid CourtB = Guid.Parse("00000000-0000-0000-0000-00000000000b");
    internal static readonly DateOnly Day1 = new(2027, 3, 6);
    internal static readonly DateOnly Day2 = new(2027, 3, 7);

    [Fact]
    public void Schedule_Knockout_PlacesTheSemifinalsSideBySide_AndTheFinalWhenBothEnd()
    {
        var request = new ScheduleRequest(
            [Match("SF1", [], "p1", "p4"), Match("SF2", [], "p2", "p3"), Match("F", ["SF1", "SF2"])],
            [Slot(CourtA, Day1, "09:00", "13:00"), Slot(CourtB, Day1, "09:00", "13:00")],
            60);

        var result = MatchScheduler.Schedule(request);

        Assert.Equal(
            ["SF1 A 03-06 09:00-10:00", "SF2 B 03-06 09:00-10:00", "F A 03-06 10:00-11:00"],
            Describe(result.Entries));
        Assert.Empty(result.Unplaced);
    }

    [Fact]
    public void Schedule_OneCourt_PlaysEachRoundAfterTheMatchesFeedingIt()
    {
        var request = new ScheduleRequest(
            [Match("SF1", [], "p1", "p4"), Match("SF2", [], "p2", "p3"), Match("F", ["SF1", "SF2"])],
            [Slot(CourtA, Day1, "09:00", "12:00")],
            60);

        var result = MatchScheduler.Schedule(request);

        Assert.Equal(
            ["SF1 A 03-06 09:00-10:00", "SF2 A 03-06 10:00-11:00", "F A 03-06 11:00-12:00"],
            Describe(result.Entries));
    }

    [Fact]
    public void Schedule_FeederEndingOnAnEarlierDay_StartsTheNextRoundAtTheNextDaysFirstSlot()
    {
        var request = new ScheduleRequest(
            [Match("SF1", [], "p1", "p4"), Match("SF2", [], "p2", "p3"), Match("F", ["SF1", "SF2"])],
            [Slot(CourtA, Day2, "10:00", "12:00"), Slot(CourtA, Day1, "18:00", "20:00")],
            60);

        var result = MatchScheduler.Schedule(request);

        Assert.Equal(
            ["SF1 A 03-06 18:00-19:00", "SF2 A 03-06 19:00-20:00", "F A 03-07 10:00-11:00"],
            Describe(result.Entries));
    }

    [Fact]
    public void Schedule_TightSlots_ReportNoSlot_AndTheNextRoundWaitsForThePreviousOne()
    {
        var request = new ScheduleRequest(
            [Match("SF1", [], "p1", "p4"), Match("SF2", [], "p2", "p3"), Match("F", ["SF1", "SF2"])],
            [Slot(CourtA, Day1, "09:00", "10:30")],
            60);

        var result = MatchScheduler.Schedule(request);

        Assert.Equal(["SF1 A 03-06 09:00-10:00"], Describe(result.Entries));
        Assert.Equal(
            [new UnplacedMatch("SF2", UnplacedReason.NoSlot), new UnplacedMatch("F", UnplacedReason.WaitingForPreviousRound)],
            result.Unplaced);
    }

    [Fact]
    public void Schedule_SlotShorterThanTheDuration_IsNeverUsed()
    {
        var request = new ScheduleRequest(
            [Match("M1", [], "p1", "p2")],
            [Slot(CourtA, Day1, "09:00", "10:29")],
            90);

        var result = MatchScheduler.Schedule(request);

        Assert.Empty(result.Entries);
        Assert.Equal([new UnplacedMatch("M1", UnplacedReason.NoSlot)], result.Unplaced);
    }

    [Fact]
    public void Schedule_NoSlotsAtAll_LeavesEveryMatchUnplaced()
    {
        var result = MatchScheduler.Schedule(new ScheduleRequest([Match("M1", [], "p1", "p2")], [], 60));

        Assert.Equal([new UnplacedMatch("M1", UnplacedReason.NoSlot)], result.Unplaced);
    }

    [Fact]
    public void Schedule_AParticipantNeverPlaysTwoMatchesAtOnce()
    {
        var request = new ScheduleRequest(
            [Match("M1", [], "p1", "p2"), Match("M2", [], "p1", "p3"), Match("M3", [], "p4", "p5")],
            [Slot(CourtA, Day1, "09:00", "11:00"), Slot(CourtB, Day1, "09:00", "11:00")],
            60);

        var result = MatchScheduler.Schedule(request);

        Assert.Equal(
            ["M1 A 03-06 09:00-10:00", "M3 B 03-06 09:00-10:00", "M2 A 03-06 10:00-11:00"],
            Describe(result.Entries));
    }

    [Fact]
    public void Schedule_AvailableWindows_PlaceTheMatchInsideThem()
    {
        var request = new ScheduleRequest(
            [Match("M1", [], "p1", "p2")],
            [Slot(CourtA, Day1, "09:00", "22:00")],
            90,
            Availability: new Dictionary<string, RegistrationAvailability>
            {
                ["p1"] = Availability(AvailabilityKind.Available, Window(Day1, "18:30", "21:00")),
            });

        var result = MatchScheduler.Schedule(request);

        Assert.Equal(["M1 A 03-06 18:30-20:00"], Describe(result.Entries));
    }

    [Fact]
    public void Schedule_UnavailableWindows_PlaceTheMatchOutsideThem()
    {
        var request = new ScheduleRequest(
            [Match("M1", [], "p1", "p2")],
            [Slot(CourtA, Day1, "09:00", "22:00")],
            60,
            Availability: new Dictionary<string, RegistrationAvailability>
            {
                ["p2"] = Availability(AvailabilityKind.Unavailable, Window(Day1, "08:00", "12:15")),
            });

        var result = MatchScheduler.Schedule(request);

        Assert.Equal(["M1 A 03-06 12:15-13:15"], Describe(result.Entries));
    }

    [Fact]
    public void Schedule_AvailableOnlyOnAnotherDay_MovesTheMatchToThatDay()
    {
        var request = new ScheduleRequest(
            [Match("M1", [], "p1", "p2")],
            [Slot(CourtA, Day1, "09:00", "22:00"), Slot(CourtA, Day2, "09:00", "22:00")],
            60,
            Availability: new Dictionary<string, RegistrationAvailability>
            {
                ["p1"] = Availability(AvailabilityKind.Available, Window(Day2, "15:00", "17:00")),
            });

        Assert.Equal(["M1 A 03-07 15:00-16:00"], Describe(MatchScheduler.Schedule(request).Entries));
    }

    [Fact]
    public void Schedule_ConflictingAvailability_ReportsParticipantUnavailable()
    {
        var request = new ScheduleRequest(
            [Match("M1", [], "p1", "p2"), Match("M2", [], "p3", "p4")],
            [Slot(CourtA, Day1, "09:00", "22:00")],
            60,
            Availability: new Dictionary<string, RegistrationAvailability>
            {
                ["p1"] = Availability(AvailabilityKind.Available, Window(Day1, "09:00", "11:00")),
                ["p2"] = Availability(AvailabilityKind.Unavailable, Window(Day1, "08:00", "12:00")),
            });

        var result = MatchScheduler.Schedule(request);

        Assert.Equal(["M2 A 03-06 09:00-10:00"], Describe(result.Entries));
        Assert.Equal([new UnplacedMatch("M1", UnplacedReason.ParticipantUnavailable)], result.Unplaced);
    }

    [Fact]
    public void Schedule_AvailableWithoutWindows_DoesNotRestrict()
    {
        var request = new ScheduleRequest(
            [Match("M1", [], "p1", "p2")],
            [Slot(CourtA, Day1, "09:00", "10:00")],
            60,
            Availability: new Dictionary<string, RegistrationAvailability>
            {
                ["p1"] = Availability(AvailabilityKind.Available),
            });

        Assert.Equal(["M1 A 03-06 09:00-10:00"], Describe(MatchScheduler.Schedule(request).Entries));
    }

    [Fact]
    public void Schedule_LockedEntries_AreKept_AndBlockTheirCourtAndParticipants()
    {
        var request = new ScheduleRequest(
            [Match("M1", [], "p1", "p2"), Match("M2", [], "p3", "p4"), Match("M3", [], "p1", "p5")],
            [Slot(CourtA, Day1, "09:00", "13:00"), Slot(CourtB, Day1, "09:00", "13:00")],
            60,
            Fixed: [new ScheduledMatch("M1", CourtB, Day1, T("09:00"), T("10:00"), Locked: true)]);

        var result = MatchScheduler.Schedule(request);

        Assert.Equal(
            ["M1 B 03-06 09:00-10:00 locked", "M2 A 03-06 09:00-10:00", "M3 A 03-06 11:00-12:00"],
            Describe(result.Entries));
        Assert.Empty(result.Unplaced);
    }

    [Fact]
    public void Schedule_LockedEntryOutsideEverySlot_IsStillKept()
    {
        var locked = new ScheduledMatch("F", CourtA, Day2, T("20:00"), T("21:30"), Locked: true);
        var request = new ScheduleRequest(
            [Match("SF1", [], "p1", "p4"), Match("SF2", [], "p2", "p3"), Match("F", ["SF1", "SF2"])],
            [Slot(CourtA, Day1, "09:00", "13:00")],
            60,
            Fixed: [locked]);

        var result = MatchScheduler.Schedule(request);

        Assert.Contains(locked, result.Entries);
        Assert.Equal(3, result.Entries.Count);
    }

    [Fact]
    public void Schedule_PrefersARestOfOneDurationBetweenAParticipantsMatchesOnTheSameDay()
    {
        // A zone of three: p1 plays twice; the second match waits one duration instead of following on at 10:00.
        var request = new ScheduleRequest(
            [Match("M1", [], "p1", "p2"), Match("M2", [], "p1", "p3")],
            [Slot(CourtA, Day1, "09:00", "15:00")],
            60);

        Assert.Equal(
            ["M1 A 03-06 09:00-10:00", "M2 A 03-06 11:00-12:00"],
            Describe(MatchScheduler.Schedule(request).Entries));
    }

    [Fact]
    public void Schedule_RestIsOnlyAPreference_BackToBackWhenNothingElseFits()
    {
        var request = new ScheduleRequest(
            [Match("M1", [], "p1", "p2"), Match("M2", [], "p1", "p3"), Match("M3", [], "p2", "p3")],
            [Slot(CourtA, Day1, "09:00", "12:00")],
            60);

        var result = MatchScheduler.Schedule(request);

        // M2 takes the rest at 11:00; M3 then has no rested start left that day and follows on at 10:00.
        Assert.Equal(
            ["M1 A 03-06 09:00-10:00", "M3 A 03-06 10:00-11:00", "M2 A 03-06 11:00-12:00"],
            Describe(result.Entries));
        Assert.Empty(result.Unplaced);
    }

    [Fact]
    public void Schedule_RestPreference_NeverMovesAMatchToALaterDay()
    {
        var request = new ScheduleRequest(
            [Match("M1", [], "p1", "p2"), Match("M2", [], "p1", "p3")],
            [Slot(CourtA, Day1, "09:00", "11:00"), Slot(CourtA, Day2, "09:00", "11:00")],
            60);

        Assert.Equal(
            ["M1 A 03-06 09:00-10:00", "M2 A 03-06 10:00-11:00"],
            Describe(MatchScheduler.Schedule(request).Entries));
    }

    [Fact]
    public void Schedule_SameInput_GivesTheSameSchedule()
    {
        var request = new ScheduleRequest(
            Enumerable.Range(1, 12).Select(i => Match($"M{i}", [], $"p{i}", $"p{i + 12}")).ToList(),
            [Slot(CourtB, Day1, "09:00", "12:00"), Slot(CourtA, Day1, "09:00", "12:00"), Slot(CourtA, Day2, "09:00", "12:00")],
            45);

        var first = MatchScheduler.Schedule(request);
        var second = MatchScheduler.Schedule(request);

        Assert.Equal(first.Entries, second.Entries);
        Assert.Equal(first.Unplaced, second.Unplaced);
        // Between starts at the same time, the slot listed first wins: court B before court A.
        Assert.Equal("M1 B 03-06 09:00-09:45", Describe(first.Entries)[0]);
        Assert.Equal("M2 A 03-06 09:00-09:45", Describe(first.Entries)[1]);
    }

    [Theory]
    [InlineData(14)]
    [InlineData(301)]
    public void Schedule_DurationOutsideTheRange_Throws(int minutes)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            MatchScheduler.Schedule(new ScheduleRequest([], [], minutes)));
    }

    [Fact]
    public void Check_AFreeEntryInsideASlot_HasNoWarnings()
    {
        var request = new ScheduleRequest(
            [Match("SF1", [], "p1", "p4"), Match("SF2", [], "p2", "p3"), Match("F", ["SF1", "SF2"])],
            [Slot(CourtA, Day1, "09:00", "13:00")],
            60,
            Fixed: [Entry("SF1", CourtA, "09:00", "10:00"), Entry("SF2", CourtA, "10:00", "11:00")]);

        Assert.Empty(MatchScheduler.Check(request, Entry("F", CourtA, "11:00", "12:00")));
    }

    [Fact]
    public void Check_ReportsEveryRuleTheEntryBreaks_InContractOrder()
    {
        var request = new ScheduleRequest(
            [Match("SF1", [], "p1", "p4"), Match("SF2", [], "p2", "p3"), Match("F", ["SF1", "SF2"], "p1", "p2"), Match("X", [], "p2", "p9")],
            [Slot(CourtA, Day1, "09:00", "10:00")],
            60,
            Fixed:
            [
                Entry("SF1", CourtA, "09:00", "10:00"),
                Entry("SF2", CourtB, "10:00", "11:00"),
                Entry("X", CourtB, "09:30", "10:30"),
            ],
            Availability: new Dictionary<string, RegistrationAvailability>
            {
                ["p1"] = Availability(AvailabilityKind.Unavailable, Window(Day1, "09:00", "09:30")),
            });

        var warnings = MatchScheduler.Check(request, Entry("F", CourtA, "09:15", "10:15"));

        Assert.Equal(
            [
                ScheduleWarning.CourtBusy, ScheduleWarning.OutsideSlot, ScheduleWarning.ParticipantUnavailable,
                ScheduleWarning.ParticipantBusy, ScheduleWarning.BeforePreviousRound,
            ],
            warnings);
    }

    [Fact]
    public void Check_IgnoresTheMatchsOwnStoredEntry_AndOtherDays()
    {
        var request = new ScheduleRequest(
            [Match("M1", [], "p1", "p2"), Match("M2", [], "p1", "p3")],
            [Slot(CourtA, Day2, "09:00", "12:00")],
            60,
            Fixed:
            [
                Entry("M1", CourtA, "09:00", "10:00"),
                new ScheduledMatch("M2", CourtA, Day1, T("09:00"), T("10:00")),
            ]);

        Assert.Empty(MatchScheduler.Check(request, new ScheduledMatch("M1", CourtA, Day2, T("09:00"), T("10:00"))));
    }

    internal static SchedulableMatch Match(string id, string[] feeders, params string[] participants) =>
        new(id, feeders, participants);

    internal static CourtSlot Slot(Guid court, DateOnly date, string start, string end) => new(court, date, T(start), T(end));

    internal static ScheduledMatch Entry(string matchId, Guid court, string start, string end) =>
        new(matchId, court, Day1, T(start), T(end));

    internal static TimeOnly T(string value) => TimeOnly.ParseExact(value, "HH:mm", CultureInfo.InvariantCulture);

    internal static AvailabilityWindow Window(DateOnly date, string start, string end) => new(date, T(start), T(end));

    internal static RegistrationAvailability Availability(AvailabilityKind kind, params AvailabilityWindow[] windows) =>
        RegistrationAvailability.Reconstitute(kind, windows);

    internal static List<string> Describe(IEnumerable<ScheduledMatch> entries) =>
        entries.Select(entry => string.Create(
                CultureInfo.InvariantCulture,
                $"{entry.MatchId} {(entry.CourtId == CourtA ? "A" : entry.CourtId == CourtB ? "B" : "?")} {entry.Date:MM-dd} {entry.Start:HH:mm}-{entry.End:HH:mm}{(entry.Locked ? " locked" : string.Empty)}"))
            .ToList();
}
