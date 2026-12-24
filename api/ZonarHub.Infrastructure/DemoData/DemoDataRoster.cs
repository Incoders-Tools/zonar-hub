using ZonarHub.Application.Features.Players;
using ZonarHub.Domain.Registrations;

namespace ZonarHub.Infrastructure.DemoData;

/// <summary>One demo registration to create: the status it should end in and its participants (indexes into the players).</summary>
/// <param name="Target">Confirmed, pending, waitlisted or cancelled.</param>
/// <param name="ForGenderReview">The pair whose first player has the <c>unspecified</c> gender.</param>
/// <param name="Notes">The registration's notes; null takes <see cref="DemoDataSeeder.Notes"/>.</param>
/// <param name="Team">
/// For a teams tournament: the team made of the participants (the first one captain), created before the registration
/// registers it.
/// </param>
internal sealed record DemoEntry(
    RegistrationStatus Target,
    bool ForGenderReview,
    IReadOnlyList<int> PlayerIndexes,
    string? Notes = null,
    DemoTeam? Team = null);

/// <summary>A demo team to create from a registration's participants.</summary>
internal sealed record DemoTeam(string Name, Guid SportId);

/// <summary>The first-name list of a demo player.</summary>
internal enum DemoNames
{
    Male,
    Female,
    Unspecified,
}

/// <summary>The demo players to create and the registrations that use them.</summary>
internal sealed record DemoRoster(IReadOnlyList<PlayerBody> Players, IReadOnlyList<DemoEntry> Entries);

/// <summary>What the roster reads of the tournament and the catalogs.</summary>
/// <param name="ParticipantsPerEntry">Players per registration: the tournament's required slots (2 for doubles).</param>
/// <param name="SlotGenderId">The gender every slot requires, or null when the slots admit any gender (mixed or none).</param>
/// <param name="CategoryId">The tournament's category, or null when it has none.</param>
/// <param name="MaleGenderId">The <c>male</c> player gender, used when the slots admit any gender.</param>
/// <param name="FemaleGenderId">The <c>female</c> player gender, used when the slots admit any gender.</param>
/// <param name="UnspecifiedGenderId">The <c>unspecified</c> player gender, when the catalog has it.</param>
/// <param name="ActiveCategories">Active categories by level, for tournaments without a category and for the spare players.</param>
internal sealed record DemoRosterInput(
    int ParticipantsPerEntry,
    Guid? SlotGenderId,
    Guid? CategoryId,
    Guid? MaleGenderId,
    Guid? FemaleGenderId,
    Guid? UnspecifiedGenderId,
    IReadOnlyList<(Guid Id, int Level)> ActiveCategories,
    DateOnly Today);

/// <summary>
/// Builds the demo data of one tournament: 6 confirmed, 3 pending, 2 waitlisted and 1 cancelled registrations, one
/// pending pair whose first player has the <c>unspecified</c> gender (when the catalog has it), and 2 spare players with
/// a neighbouring category that are not registered. Each registration has its own players, because a player holds at
/// most one active registration per tournament; with doubles that is 28 players.
/// </summary>
/// <remarks>
/// Registered players take the tournament's gender and category, so they pass the eligibility rules with any category
/// tolerance; a tournament without a gender (or mixed) gets pairs of one man and one woman, one without a category gets
/// categories in rotation. Names are Argentine and the last name ends with <see cref="DemoMark"/>; emails are
/// <c>demo+N@zonarhub.test</c>, documents 8 digits from 90000001 and phones <c>+54 9 11 5555-NNNN</c>, all fake.
/// </remarks>
internal static class DemoDataRoster
{
    /// <summary>Suffix of every demo player's last name.</summary>
    public const string DemoMark = "(Demo)";

    /// <summary>The local part prefix and the domain of the demo players' emails.</summary>
    public const string EmailPrefix = "demo+";
    public const string EmailDomain = "@zonarhub.test";

    public const int SparePlayers = 2;

    /// <summary>Demo player N has the document <c>DocumentBase + N</c> (8 digits from 90000001).</summary>
    public const int DocumentBase = 90_000_000;

    private static readonly RegistrationStatus[] Plan =
    [
        RegistrationStatus.Confirmed, RegistrationStatus.Confirmed, RegistrationStatus.Confirmed,
        RegistrationStatus.Confirmed, RegistrationStatus.Confirmed, RegistrationStatus.Confirmed,
        RegistrationStatus.Pending, RegistrationStatus.Pending, RegistrationStatus.Pending,
        RegistrationStatus.Waitlisted, RegistrationStatus.Waitlisted,
        RegistrationStatus.Cancelled,
    ];

    private static readonly string[] MaleNames =
    [
        "Martín", "Santiago", "Joaquín", "Matías", "Facundo", "Nicolás", "Lucas",
        "Tomás", "Agustín", "Gonzalo", "Federico", "Juan Ignacio", "Franco", "Ezequiel",
    ];

    private static readonly string[] FemaleNames =
    [
        "Sofía", "Valentina", "Camila", "Lucía", "Florencia", "Micaela", "Agustina",
        "Julieta", "Carolina", "Milagros", "Paula", "Rocío", "Belén", "Antonella",
    ];

    private static readonly string[] UnspecifiedNames = ["Alex", "Noa"];

    private static readonly string[] LastNames =
    [
        "González", "Rodríguez", "Fernández", "López", "Martínez", "García", "Pérez",
        "Romero", "Sánchez", "Díaz", "Álvarez", "Torres", "Ruiz", "Ramírez",
        "Flores", "Acosta", "Benítez", "Medina", "Herrera", "Suárez", "Aguirre",
        "Giménez", "Molina", "Castro", "Ortiz", "Silva", "Rojas", "Sosa",
    ];

    private static readonly string[] Clubs = ["Padel Norte", "Club Social Palermo", "La Pared Padel", "Punto de Oro"];

    /// <summary>The email of demo player <paramref name="number"/> (1-based).</summary>
    public static string Email(int number) => $"{EmailPrefix}{number}{EmailDomain}";

    public static DemoRoster Build(DemoRosterInput input)
    {
        var players = new List<PlayerBody>();
        var entries = new List<DemoEntry>();

        foreach (var target in Plan)
            entries.Add(new DemoEntry(target, false, AddEntryPlayers(input, players, reviewFirst: false)));

        if (input.UnspecifiedGenderId is not null)
            entries.Add(new DemoEntry(RegistrationStatus.Pending, true, AddEntryPlayers(input, players, reviewFirst: true)));

        for (var spare = 0; spare < SparePlayers; spare++)
        {
            var category = NeighbourCategory(input, spare == 0 ? -1 : 1);
            players.Add(Player(input, players.Count, GenderFor(input, spare), category));
        }

        return new DemoRoster(players, entries);
    }

    private static List<int> AddEntryPlayers(DemoRosterInput input, List<PlayerBody> players, bool reviewFirst)
    {
        var indexes = new List<int>();
        for (var slot = 0; slot < input.ParticipantsPerEntry; slot++)
        {
            var gender = reviewFirst && slot == 0 ? input.UnspecifiedGenderId : GenderFor(input, slot);
            var category = input.CategoryId ?? RotatedCategory(input, players.Count);
            indexes.Add(players.Count);
            players.Add(Player(input, players.Count, gender, category));
        }

        return indexes;
    }

    private static Guid? GenderFor(DemoRosterInput input, int slot) =>
        input.SlotGenderId ?? (slot % 2 == 0 ? input.MaleGenderId : input.FemaleGenderId);

    private static Guid? RotatedCategory(DemoRosterInput input, int index) =>
        input.ActiveCategories.Count == 0 ? null : input.ActiveCategories[index % input.ActiveCategories.Count].Id;

    /// <summary>The active category one level away from the tournament's (<paramref name="direction"/> -1 or +1), else its own.</summary>
    private static Guid? NeighbourCategory(DemoRosterInput input, int direction)
    {
        if (input.CategoryId is not { } own)
            return RotatedCategory(input, direction < 0 ? 0 : 1);

        var level = input.ActiveCategories.Where(c => c.Id == own).Select(c => (int?)c.Level).FirstOrDefault();
        return input.ActiveCategories.Where(c => c.Level == level + direction).Select(c => (Guid?)c.Id).FirstOrDefault() ?? own;
    }

    private static PlayerBody Player(DemoRosterInput input, int index, Guid? genderId, Guid? categoryId)
    {
        var names = genderId == input.UnspecifiedGenderId && genderId is not null
            ? DemoNames.Unspecified
            : genderId == input.FemaleGenderId && genderId is not null ? DemoNames.Female : DemoNames.Male;

        return Player(index + 1, names, genderId, categoryId, Clubs[index % Clubs.Length], withEmail: true, input.Today);
    }

    /// <summary>
    /// Demo player <paramref name="number"/> (1-based): its number gives the name, email, document, phone and birth date,
    /// so numbers continued by a later pack never repeat a document or an email. Past the last names' length the last name
    /// shifts, so a continued number does not repeat a full name either.
    /// </summary>
    /// <param name="withEmail">False leaves the email empty, for testing players without one.</param>
    public static PlayerBody Player(
        int number,
        DemoNames names,
        Guid? genderId,
        Guid? categoryId,
        string club,
        bool withEmail,
        DateOnly today)
    {
        var index = number - 1;
        var firstNames = names switch
        {
            DemoNames.Female => FemaleNames,
            DemoNames.Unspecified => UnspecifiedNames,
            _ => MaleNames,
        };

        return new PlayerBody(
            firstNames[index % firstNames.Length],
            $"{LastNames[(index + index / LastNames.Length) % LastNames.Length]} {DemoMark}",
            withEmail ? Email(number) : null,
            $"+54 9 11 5555-{number:D4}",
            (DocumentBase + number).ToString(System.Globalization.CultureInfo.InvariantCulture),
            today.AddYears(-(22 + index % 20)).AddDays(-(index * 17 % 300)),
            genderId,
            categoryId,
            club);
    }
}
