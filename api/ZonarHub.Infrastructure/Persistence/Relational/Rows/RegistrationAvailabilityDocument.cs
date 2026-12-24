namespace ZonarHub.Infrastructure.Persistence.Relational.Rows;

/// <summary>
/// JSON document of <c>tournament_registrations.availability</c> (a text column, see <c>JsonTextConversions</c>):
/// <c>{"kind":"available","windows":[{"date":"2027-01-10","start":"18:00","end":"21:00"}]}</c>.
/// </summary>
public sealed class RegistrationAvailabilityDocument
{
    /// <summary><c>available</c> or <c>unavailable</c>.</summary>
    public string Kind { get; set; } = string.Empty;

    /// <summary>Windows ordered by date, then start.</summary>
    public List<AvailabilityWindowDocument> Windows { get; set; } = [];
}

/// <summary>A window of <see cref="RegistrationAvailabilityDocument"/>: <c>yyyy-MM-dd</c> date, <c>HH:mm</c> times.</summary>
public sealed class AvailabilityWindowDocument
{
    public string Date { get; set; } = string.Empty;

    public string Start { get; set; } = string.Empty;

    public string End { get; set; } = string.Empty;
}
