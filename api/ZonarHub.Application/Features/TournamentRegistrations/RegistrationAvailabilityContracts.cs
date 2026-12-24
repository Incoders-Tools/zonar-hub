using System.Globalization;
using ZonarHub.Application.Abstractions;
using ZonarHub.Domain.Common;
using ZonarHub.Domain.Registrations;

namespace ZonarHub.Application.Features.TournamentRegistrations;

/// <summary>
/// Availability of a registration on the wire (S5 of <c>registration-and-admin-polish.md</c>): when the participants can
/// (<c>available</c>) or cannot (<c>unavailable</c>) play.
/// </summary>
/// <param name="Kind"><c>available</c> or <c>unavailable</c>.</param>
/// <param name="Windows">
/// At most 20 windows inside the tournament dates; on one date they may touch but not overlap. Omitted means none.
/// </param>
public sealed record RegistrationAvailabilityBody(string? Kind, IReadOnlyList<AvailabilityWindowBody?>? Windows = null);

/// <summary>A window of one tournament day.</summary>
/// <param name="Date">Calendar day, <c>YYYY-MM-DD</c>.</param>
/// <param name="Start">Local start time, <c>HH:mm</c> (24 h); before <paramref name="End"/>.</param>
/// <param name="End">Local end time, <c>HH:mm</c> (24 h).</param>
public sealed record AvailabilityWindowBody(string? Date, string? Start, string? End);

/// <summary>The stored availability of a registration; windows ordered by date, then start.</summary>
/// <param name="Kind"><c>available</c> or <c>unavailable</c>.</param>
public sealed record RegistrationAvailabilityResponse(string Kind, IReadOnlyList<AvailabilityWindowResponse> Windows);

/// <summary>A stored window: <c>YYYY-MM-DD</c> date and <c>HH:mm</c> times.</summary>
public sealed record AvailabilityWindowResponse(string Date, string Start, string End);

/// <summary>Body of <c>PUT …/registrations/{registrationId}/availability</c>.</summary>
/// <param name="Availability">The new availability; null clears it.</param>
/// <param name="Revision">The revision the client read; when given and no longer current the request fails with 409.</param>
public sealed record RegistrationAvailabilityUpdateBody(RegistrationAvailabilityBody? Availability, int? Revision = null);

/// <summary>Reads and writes <see cref="RegistrationAvailability"/> in its wire shape.</summary>
public static class RegistrationAvailabilityContract
{
    public const string DateFormat = "yyyy-MM-dd";
    public const string TimeFormat = "HH:mm";

    private static readonly Dictionary<AvailabilityKind, string> Kinds = new()
    {
        [AvailabilityKind.Available] = "available",
        [AvailabilityKind.Unavailable] = "unavailable",
    };

    /// <summary>The camelCase API name of a kind.</summary>
    public static string Name(AvailabilityKind kind) => Kinds[kind];

    /// <summary>
    /// The availability of <paramref name="body"/> for <paramref name="tournament"/>: null when the body is null; otherwise
    /// an exact kind name, exact <c>YYYY-MM-DD</c> dates and <c>HH:mm</c> times, then the
    /// <see cref="RegistrationAvailability.Create"/> rules. Any failure is <see cref="RegistrationErrors.InvalidAvailability"/>.
    /// </summary>
    public static Result<RegistrationAvailability?> Parse(RegistrationAvailabilityBody? body, TournamentAdminDto tournament)
    {
        if (body is null)
            return Result.Success<RegistrationAvailability?>(null);

        var kind = Kinds.Where(k => string.Equals(k.Value, body.Kind, StringComparison.Ordinal)).Select(k => (AvailabilityKind?)k.Key).FirstOrDefault();
        if (kind is null)
            return Invalid();

        var windows = new List<AvailabilityWindow>();
        foreach (var window in body.Windows ?? [])
        {
            if (window is null
                || !DateOnly.TryParseExact(window.Date, DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
                || !TimeOnly.TryParseExact(window.Start, TimeFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var start)
                || !TimeOnly.TryParseExact(window.End, TimeFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var end))
                return Invalid();

            windows.Add(new AvailabilityWindow(date, start, end));
        }

        var created = RegistrationAvailability.Create(kind.Value, windows, tournament.StartDate, tournament.EndDate);
        return created.IsSuccess ? Result.Success<RegistrationAvailability?>(created.Value) : Invalid();

        static Result<RegistrationAvailability?> Invalid() => Result.Failure<RegistrationAvailability?>(RegistrationErrors.InvalidAvailability);
    }

    /// <summary>The wire shape of stored availability; null when none.</summary>
    public static RegistrationAvailabilityResponse? ToResponse(RegistrationAvailability? availability) =>
        availability is null
            ? null
            : new RegistrationAvailabilityResponse(
                Name(availability.Kind),
                availability.Windows
                    .Select(w => new AvailabilityWindowResponse(
                        w.Date.ToString(DateFormat, CultureInfo.InvariantCulture),
                        w.Start.ToString(TimeFormat, CultureInfo.InvariantCulture),
                        w.End.ToString(TimeFormat, CultureInfo.InvariantCulture)))
                    .ToList());
}
