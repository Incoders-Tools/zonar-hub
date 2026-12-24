using System.Globalization;
using ZonarHub.Domain.Registrations;
using ZonarHub.Infrastructure.Persistence.Relational.Rows;

namespace ZonarHub.Infrastructure.Persistence.Relational.Repositories.Registrations;

/// <summary>
/// Maps <see cref="RegistrationAvailability"/> to the stored <see cref="RegistrationAvailabilityDocument"/> and back; a
/// stored kind, date or time outside these spellings is rejected on read.
/// </summary>
internal static class RegistrationAvailabilityDocuments
{
    private const string DateFormat = "yyyy-MM-dd";
    private const string TimeFormat = "HH:mm";

    private static readonly IReadOnlyDictionary<AvailabilityKind, string> Kinds = new Dictionary<AvailabilityKind, string>
    {
        [AvailabilityKind.Available] = "available",
        [AvailabilityKind.Unavailable] = "unavailable",
    };

    public static RegistrationAvailabilityDocument? ToDocument(RegistrationAvailability? availability) =>
        availability is null
            ? null
            : new RegistrationAvailabilityDocument
            {
                Kind = Kinds[availability.Kind],
                Windows = availability.Windows
                    .Select(w => new AvailabilityWindowDocument
                    {
                        Date = w.Date.ToString(DateFormat, CultureInfo.InvariantCulture),
                        Start = w.Start.ToString(TimeFormat, CultureInfo.InvariantCulture),
                        End = w.End.ToString(TimeFormat, CultureInfo.InvariantCulture),
                    })
                    .ToList(),
            };

    public static RegistrationAvailability? ToDomain(RegistrationAvailabilityDocument? document)
    {
        if (document is null)
            return null;

        var kind = Kinds.Where(k => k.Value == document.Kind).Select(k => (AvailabilityKind?)k.Key).FirstOrDefault()
            ?? throw new InvalidOperationException($"Unknown stored availability kind '{document.Kind}'.");
        return RegistrationAvailability.Reconstitute(
            kind,
            (document.Windows ?? []).Select(w => new AvailabilityWindow(
                DateOnly.ParseExact(w.Date, DateFormat, CultureInfo.InvariantCulture),
                TimeOnly.ParseExact(w.Start, TimeFormat, CultureInfo.InvariantCulture),
                TimeOnly.ParseExact(w.End, TimeFormat, CultureInfo.InvariantCulture))).ToList());
    }
}
