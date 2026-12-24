using ZonarHub.Domain.Registrations;

namespace ZonarHub.Tests.Domain.Registrations;

/// <summary>
/// Availability of a registration (S5 of registration-and-admin-polish): windows inside the tournament dates, start before
/// end, at most 20, no overlap on one date.
/// </summary>
public class RegistrationAvailabilityTests
{
    private static readonly DateOnly Starts = new(2027, 1, 10);
    private static readonly DateOnly Ends = new(2027, 1, 12);

    [Fact]
    public void Create_ValidWindows_KeepsTheKindAndOrdersTheWindowsByDateAndStart()
    {
        var result = RegistrationAvailability.Create(
            AvailabilityKind.Unavailable,
            [Window(Ends, "18:00", "20:00"), Window(Starts, "14:00", "16:00"), Window(Starts, "09:00", "11:00")],
            Starts,
            Ends);

        Assert.Equal(AvailabilityKind.Unavailable, result.Value.Kind);
        Assert.Equal(
            [Window(Starts, "09:00", "11:00"), Window(Starts, "14:00", "16:00"), Window(Ends, "18:00", "20:00")],
            result.Value.Windows);
    }

    [Fact]
    public void Create_NoWindows_IsAccepted()
    {
        var result = RegistrationAvailability.Create(AvailabilityKind.Available, [], Starts, Ends);

        Assert.Empty(result.Value.Windows);
    }

    [Fact]
    public void Create_WindowsOnTheFirstAndLastDay_AreInsideTheTournament()
    {
        var result = RegistrationAvailability.Create(
            AvailabilityKind.Available, [Window(Starts, "08:00", "09:00"), Window(Ends, "22:00", "23:59")], Starts, Ends);

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public void Create_TouchingWindowsOnOneDate_DoNotOverlap()
    {
        var result = RegistrationAvailability.Create(
            AvailabilityKind.Available, [Window(Starts, "09:00", "11:00"), Window(Starts, "11:00", "12:00")], Starts, Ends);

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public void Create_TwentyWindows_IsTheLimit()
    {
        var twenty = Enumerable.Range(0, 20).Select(i => Window(Starts, $"{i:00}:00", $"{i:00}:30")).ToList();

        Assert.True(RegistrationAvailability.Create(AvailabilityKind.Available, twenty, Starts, Ends).IsSuccess);
        Assert.Equal(
            "registrations.invalid_availability",
            RegistrationAvailability.Create(AvailabilityKind.Available, [.. twenty, Window(Ends, "10:00", "11:00")], Starts, Ends).Error.Code);
    }

    [Theory]
    [InlineData("2027-01-09", "10:00", "11:00")]
    [InlineData("2027-01-13", "10:00", "11:00")]
    [InlineData("2027-01-10", "11:00", "11:00")]
    [InlineData("2027-01-10", "12:00", "11:00")]
    public void Create_WindowOutsideTheTournamentOrNotStartingBeforeItsEnd_IsInvalid(string date, string start, string end)
    {
        var result = RegistrationAvailability.Create(
            AvailabilityKind.Available,
            [Window(DateOnly.Parse(date, System.Globalization.CultureInfo.InvariantCulture), start, end)],
            Starts,
            Ends);

        Assert.Equal("registrations.invalid_availability", result.Error.Code);
        Assert.Equal("registrations.errors.invalid_availability", result.Error.MessageKey);
        Assert.Equal(ZonarHub.Domain.Common.ErrorType.Validation, result.Error.Type);
    }

    [Theory]
    [InlineData("10:00", "12:00", "11:00", "13:00")]
    [InlineData("10:00", "12:00", "10:30", "11:30")]
    [InlineData("10:00", "12:00", "10:00", "12:00")]
    public void Create_OverlappingWindowsOnOneDate_AreInvalid(string firstStart, string firstEnd, string secondStart, string secondEnd)
    {
        var result = RegistrationAvailability.Create(
            AvailabilityKind.Available,
            [Window(Starts, firstStart, firstEnd), Window(Starts, secondStart, secondEnd)],
            Starts,
            Ends);

        Assert.Equal("registrations.invalid_availability", result.Error.Code);
    }

    [Fact]
    public void Create_SameHoursOnTwoDates_DoNotOverlap()
    {
        var result = RegistrationAvailability.Create(
            AvailabilityKind.Available, [Window(Starts, "10:00", "12:00"), Window(Ends, "10:00", "12:00")], Starts, Ends);

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public void Create_UnknownKind_IsInvalid()
    {
        Assert.Equal(
            "registrations.invalid_availability",
            RegistrationAvailability.Create((AvailabilityKind)99, [], Starts, Ends).Error.Code);
    }

    [Fact]
    public void Create_MissingWindowList_IsInvalid()
    {
        Assert.Equal(
            "registrations.invalid_availability",
            RegistrationAvailability.Create(AvailabilityKind.Available, null!, Starts, Ends).Error.Code);
    }

    internal static AvailabilityWindow Window(DateOnly date, string start, string end) =>
        new(date, TimeOnly.ParseExact(start, "HH:mm"), TimeOnly.ParseExact(end, "HH:mm"));
}
