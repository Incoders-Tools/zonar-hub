using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ZonarHub.Application.Abstractions;
using ZonarHub.Application.Features.AdminTournaments.Create;
using ZonarHub.Application.Features.Complexes.SaveWithCourts;
using ZonarHub.Application.Features.OrganizationSports.Set;
using ZonarHub.Application.Features.Players;
using ZonarHub.Domain.Registrations;
using ZonarHub.Infrastructure.Persistence.Relational;

namespace ZonarHub.Infrastructure.DemoData;

/// <summary>Catalog ids the multisport plan needs; a category level the catalog lacks (or has inactive) is absent.</summary>
internal sealed record DemoMultisportCatalog(
    Guid TenisId,
    Guid PickleballId,
    Guid FutbolId,
    Guid RugbyId,
    Guid SingleId,
    Guid DoublesId,
    Guid TeamsId,
    Guid MaleId,
    Guid FemaleId,
    Guid MixedId,
    IReadOnlyDictionary<int, Guid> CategoriesByLevel);

/// <summary>One demo tournament of the pack and the roster registered in it.</summary>
/// <param name="Key">The tournament key, starting with the pack's marker prefix.</param>
/// <param name="MaxPairs">The tournament's places (pairs, players or teams).</param>
/// <param name="TeamSize">The member limits of a teams tournament; null for any other modality.</param>
internal sealed record DemoPackTournament(
    string Key,
    string Name,
    Guid SportId,
    Guid ModalityId,
    Guid? GenderId,
    Guid? CategoryId,
    int CategoryTolerance,
    int MaxPairs,
    string Description,
    DemoRoster Roster,
    DemoTeamSize? TeamSize = null);

/// <summary>The fewest and most members of a team registered in a demo teams tournament.</summary>
internal sealed record DemoTeamSize(int Min, int Max);

/// <summary>The multisport pack's tournaments and the spare padel players of the tournament from the slug.</summary>
internal sealed record DemoMultisportPlan(IReadOnlyList<DemoPackTournament> Tournaments, IReadOnlyList<PlayerBody> SparePadelPlayers);

/// <summary>
/// The <c>multisport</c> demo pack: enables tenis, pickleball, futbol and rugby for the organization (keeping its sports),
/// adds a demo complex with courts for them, creates one public tournament per sport with an open registration window
/// and registers demo players and teams in it, and adds spare padel players with emails, not registered, to the
/// tournament from <c>DemoData:TournamentSlug</c>.
/// </summary>
/// <remarks>
/// The registration window opens today (API clock, UTC) and closes in <see cref="RegistrationDays"/> days; the
/// tournaments are played a week later. Player numbers continue after the highest demo number of the organization
/// (<see cref="DemoDataRoster.Player"/>), so emails and documents never repeat. The futbol and rugby tournaments register
/// teams: each team is created from its demo players (the first one captain, notes <see cref="DemoDataSeeder.TeamNotes"/>)
/// and registered by its id, with the team name also in the registration's notes and as the players' club.
/// </remarks>
internal static class DemoMultisportPack
{
    internal const string ComplexKey = "demo-multisport";
    internal const string ComplexName = "Complejo Demo Multideporte";
    internal const string TournamentStatus = "upcoming";

    /// <summary>Days the registration window stays open, from today.</summary>
    internal const int RegistrationDays = 20;

    /// <summary>Days from today to the first tournament day.</summary>
    internal const int StartDays = 27;

    internal const int SparePadelPlayers = 6;

    /// <summary>The first digits of the documents 90000001 to 90009999 that demo players get.</summary>
    private const string DemoDocumentPrefix = "9000";

    private static readonly RegistrationStatus C = RegistrationStatus.Confirmed;
    private static readonly RegistrationStatus P = RegistrationStatus.Pending;
    private static readonly RegistrationStatus W = RegistrationStatus.Waitlisted;

    private static readonly string[] FutbolTeams =
        ["Los Halcones", "Real Potrero", "Atlético Barrio", "Deportivo Esquina", "Unidos FC", "La Pelota Cansada"];

    private static readonly string[] RugbyTeams = ["Los Toros", "Club Scrum", "Pumitas del Sur", "Los Tackles"];

    /// <summary>The prefix of a team registration's notes; the team name follows it.</summary>
    internal const string TeamNotesPrefix = "Demo: equipo ";

    /// <summary>The pack's teams tournaments: the sport key (its tournament key is <see cref="Key"/>) and the member limits.</summary>
    internal static readonly (string SportKey, DemoTeamSize Size)[] TeamTournaments =
    [
        ("futbol", new DemoTeamSize(5, 10)),
        ("rugby", new DemoTeamSize(7, 12)),
    ];

    private static readonly string[] PadelClubs = ["Padel Norte", "Club Social Palermo", "La Pared Padel", "Punto de Oro"];

    /// <summary>The courts of the demo complex: name and sport key.</summary>
    private static readonly (string Name, string SportKey)[] Courts =
    [
        ("Demo Tenis 1", "tenis"), ("Demo Tenis 2", "tenis"),
        ("Demo Pickleball 1", "pickleball"), ("Demo Pickleball 2", "pickleball"),
        ("Demo Fútbol 5", "futbol"), ("Demo Rugby", "rugby"),
    ];

    /// <summary>Builds the pack's tournaments and players, numbering the players from <paramref name="firstNumber"/>.</summary>
    /// <param name="padelGenderId">The players' gender for the slug tournament: its own when players can have it, else male.</param>
    /// <param name="padelCategoryId">The slug tournament's category, given to its spare players.</param>
    public static DemoMultisportPlan Build(
        DemoMultisportCatalog catalog,
        int firstNumber,
        DateOnly today,
        Guid padelGenderId,
        Guid? padelCategoryId)
    {
        var number = firstNumber;
        Guid? Level(int level) => catalog.CategoriesByLevel.TryGetValue(level, out var id) ? id : null;
        DemoNames Names(Guid genderId) => genderId == catalog.FemaleId ? DemoNames.Female : DemoNames.Male;
        PlayerBody Next(Guid genderId, Guid? categoryId, string club, bool withEmail = true) =>
            DemoDataRoster.Player(number++, Names(genderId), genderId, categoryId, club, withEmail, today);

        var tournaments = new List<DemoPackTournament>
        {
            Tenis(catalog, Level, Next),
            Pickleball(catalog, Level, Next),
            Teams(
                "futbol", "Demo Fútbol 5 Libre", catalog.FutbolId, catalog.TeamsId, genderId: null, maxPairs: 8,
                FutbolTeams, [C, C, C, P, P, W], teamSize: 6, TeamTournaments[0].Size,
                slot => slot == 5 ? catalog.FemaleId : catalog.MaleId, Next),
            Teams(
                "rugby", "Demo Rugby Seven", catalog.RugbyId, catalog.TeamsId, catalog.MaleId, maxPairs: 6,
                RugbyTeams, [C, C, P, W], teamSize: 7, TeamTournaments[1].Size,
                _ => catalog.MaleId, Next),
        };

        var spares = Enumerable.Range(0, SparePadelPlayers)
            .Select(index => Next(padelGenderId, padelCategoryId, PadelClubs[index % PadelClubs.Length]))
            .ToList();

        return new DemoMultisportPlan(tournaments, spares);
    }

    /// <summary>
    /// Men's singles of 5ª with a category tolerance of 1: 4 confirmed (one player of 4ª, inside the tolerance), 2 pending
    /// (one player without email), 1 waitlisted; spares of 3ª (outside the tolerance) and of 5ª without email.
    /// </summary>
    private static DemoPackTournament Tenis(
        DemoMultisportCatalog catalog,
        Func<int, Guid?> level,
        Func<Guid, Guid?, string, bool, PlayerBody> next)
    {
        const string club = "Tenis Club Demo";
        var category = level(5);
        var players = new List<PlayerBody>();
        var entries = new List<DemoEntry>();
        RegistrationStatus[] plan = [C, C, C, C, P, P, W];
        for (var entry = 0; entry < plan.Length; entry++)
        {
            entries.Add(new DemoEntry(plan[entry], false, [players.Count]));
            players.Add(next(catalog.MaleId, entry == 3 ? level(4) ?? category : category, club, entry != 5));
        }

        players.Add(next(catalog.MaleId, level(3) ?? category, club, true));
        players.Add(next(catalog.MaleId, category, club, false));

        return new DemoPackTournament(
            Key("tenis"), "Demo Tenis Singles", catalog.TenisId, catalog.SingleId, catalog.MaleId, category,
            CategoryTolerance: 1, MaxPairs: 8, Description("tenis singles"), new DemoRoster(players, entries));
    }

    /// <summary>
    /// Mixed doubles of 6ª with a category tolerance of 1, a man and a woman per pair: 3 confirmed (one woman of 7ª), 2
    /// pending (one woman without email), 1 waitlisted; one spare man and one spare woman.
    /// </summary>
    private static DemoPackTournament Pickleball(
        DemoMultisportCatalog catalog,
        Func<int, Guid?> level,
        Func<Guid, Guid?, string, bool, PlayerBody> next)
    {
        const string club = "Pickleball Demo";
        var category = level(6);
        var players = new List<PlayerBody>();
        var entries = new List<DemoEntry>();
        RegistrationStatus[] plan = [C, C, C, P, P, W];
        for (var entry = 0; entry < plan.Length; entry++)
        {
            entries.Add(new DemoEntry(plan[entry], false, [players.Count, players.Count + 1]));
            players.Add(next(catalog.MaleId, category, club, true));
            players.Add(next(catalog.FemaleId, entry == 2 ? level(7) ?? category : category, club, entry != 4));
        }

        players.Add(next(catalog.MaleId, category, club, true));
        players.Add(next(catalog.FemaleId, category, club, true));

        return new DemoPackTournament(
            Key("pickleball"), "Demo Pickleball Dobles Mixto", catalog.PickleballId, catalog.DoublesId, catalog.MixedId,
            category, CategoryTolerance: 1, MaxPairs: 8, Description("pickleball dobles mixto"), new DemoRoster(players, entries));
    }

    /// <summary>
    /// One team per registration, made of its own <paramref name="teamSize"/> players (the first one captain); every third
    /// player has no email.
    /// </summary>
    /// <param name="limits">The tournament's member limits.</param>
    private static DemoPackTournament Teams(
        string sportKey,
        string name,
        Guid sportId,
        Guid teamsId,
        Guid? genderId,
        int maxPairs,
        IReadOnlyList<string> teams,
        IReadOnlyList<RegistrationStatus> plan,
        int teamSize,
        DemoTeamSize limits,
        Func<int, Guid> genderOfSlot,
        Func<Guid, Guid?, string, bool, PlayerBody> next)
    {
        var players = new List<PlayerBody>();
        var entries = new List<DemoEntry>();
        for (var team = 0; team < plan.Count; team++)
        {
            var indexes = Enumerable.Range(players.Count, teamSize).ToList();
            entries.Add(new DemoEntry(plan[team], false, indexes, TeamNotesPrefix + teams[team], new DemoTeam(teams[team], sportId)));
            for (var slot = 0; slot < teamSize; slot++)
                players.Add(next(genderOfSlot(slot), null, teams[team], slot % 3 != 2));
        }

        return new DemoPackTournament(
            Key(sportKey), name, sportId, teamsId, genderId, CategoryId: null, CategoryTolerance: 0, maxPairs,
            Description(sportKey == "futbol" ? "fútbol 5" : "rugby seven"), new DemoRoster(players, entries), limits);
    }

    /// <summary>The key of the pack's tournament of <paramref name="sportKey"/>.</summary>
    internal static string Key(string sportKey) => DemoDataPacks.MarkerPrefix(DemoDataPacks.MultisportPack) + sportKey;

    private static string Description(string what) =>
        $"Torneo de demostración de {what}: los jugadores y las inscripciones son datos de ejemplo.";

    /// <summary>Runs the pack for the organization of <paramref name="target"/>; returns its summary.</summary>
    public static async Task<string> SeedAsync(
        ZonarHubDbContext context,
        ServiceProvider services,
        DemoPackTarget target,
        TextWriter error,
        CancellationToken cancellationToken)
    {
        var organizationId = target.OrganizationId;
        var sports = await context.Sports.AsNoTracking().Where(s => s.IsActive).ToDictionaryAsync(s => s.Key, s => s.Id, cancellationToken);
        var modalities = await context.TournamentModalities.AsNoTracking().Where(m => m.IsActive)
            .ToDictionaryAsync(m => m.Key, m => m.Id, cancellationToken);
        var genders = await context.Genders.AsNoTracking().Where(g => g.IsActive)
            .ToDictionaryAsync(g => g.Key, g => new { g.Id, g.AppliesToPlayers }, cancellationToken);
        var categories = await context.Categories.AsNoTracking().Where(c => c.IsActive)
            .ToDictionaryAsync(c => c.Level, c => c.Id, cancellationToken);

        static Guid Required<T>(IReadOnlyDictionary<string, T> catalog, string key, string what, Func<T, Guid> id) =>
            catalog.TryGetValue(key, out var value)
                ? id(value)
                : throw new InvalidOperationException($"the {what} '{key}' is missing or inactive in the catalog.");

        var catalog = new DemoMultisportCatalog(
            Required(sports, "tenis", "sport", id => id),
            Required(sports, "pickleball", "sport", id => id),
            Required(sports, "futbol", "sport", id => id),
            Required(sports, "rugby", "sport", id => id),
            Required(modalities, "single", "modality", id => id),
            Required(modalities, "doubles", "modality", id => id),
            Required(modalities, "teams", "modality", id => id),
            Required(genders, "male", "gender", g => g.Id),
            Required(genders, "female", "gender", g => g.Id),
            Required(genders, "mixed", "gender", g => g.Id),
            categories);

        var sportsAdded = await EnableSportsAsync(context, services, target, catalog, cancellationToken);
        var (complexId, courtsBySport, courtsCreated) = await EnsureComplexAsync(context, services, organizationId, sports, cancellationToken);

        var today = DateOnly.FromDateTime(services.GetRequiredService<IClock>().UtcNow);
        var padelGender = target.GenderId is { } genderId && genders.Values.Any(g => g.Id == genderId && g.AppliesToPlayers)
            ? genderId
            : catalog.MaleId;
        var plan = Build(catalog, await NextPlayerNumberAsync(context, organizationId, cancellationToken), today, padelGender, target.CategoryId);

        // The tournaments are the pack's marker: create them all before any player.
        var created = new List<(DemoPackTournament Plan, Guid Id)>();
        foreach (var tournament in plan.Tournaments)
        {
            var result = await DemoDataSeeder.SendAsync(services, new CreateTournamentCommand(
                organizationId,
                tournament.Name,
                tournament.Key,
                complexId,
                tournament.SportId,
                tournament.CategoryId,
                tournament.GenderId,
                tournament.ModalityId,
                TournamentTypeId: null,
                RuleSetId: null,
                TournamentStatus,
                today.AddDays(StartDays),
                today.AddDays(StartDays + 1),
                today,
                today.AddDays(RegistrationDays),
                tournament.MaxPairs,
                tournament.Description,
                Rules: null,
                ImageUrl: null,
                CoverImageUrl: null,
                RegistrationFeePerPair: null,
                PrizeMoney: null,
                PointsToAward: null,
                SumValue: null,
                Observations: null,
                IsActive: true,
                courtsBySport.TryGetValue(tournament.SportId, out var courts) ? courts : [],
                IsPublic: true,
                tournament.CategoryTolerance,
                tournament.TeamSize?.Min,
                tournament.TeamSize?.Max), cancellationToken);
            if (result.IsFailure)
                throw new InvalidOperationException($"the tournament '{tournament.Name}' was refused ({result.Error.Code}).");

            created.Add((tournament, result.Value.Id));
        }

        var summaries = new List<string>();
        foreach (var (tournament, id) in created)
            summaries.Add($"{tournament.Name}: {await DemoDataSeeder.SeedAsync(services, id, organizationId, tournament.Roster, error, cancellationToken)}");

        foreach (var player in plan.SparePadelPlayers)
        {
            var result = await DemoDataSeeder.SendAsync(services, new CreatePlayerCommand(organizationId, player), cancellationToken);
            if (result.IsFailure)
                throw new InvalidOperationException($"the player {player.Email} was refused ({result.Error.Code}).");
        }

        var complex = courtsCreated > 0
            ? $"created the complex '{ComplexName}' with {courtsCreated} court(s)"
            : $"kept the complex '{ComplexName}'";
        return $"enabled {sportsAdded} sport(s), {complex}, created {created.Count} tournament(s); " +
            string.Join("; ", summaries) +
            $"; {plan.SparePadelPlayers.Count} spare player(s) for the tournament from {DemoDataSeeder.TournamentSlugSetting}";
    }

    /// <summary>Adds the pack's sports to the organization's enabled ones (the slug tournament's sport included); the count added.</summary>
    private static async Task<int> EnableSportsAsync(
        ZonarHubDbContext context,
        ServiceProvider services,
        DemoPackTarget target,
        DemoMultisportCatalog catalog,
        CancellationToken cancellationToken)
    {
        var enabled = await context.OrganizationSports.AsNoTracking()
            .Where(s => s.OrganizationId == target.OrganizationId)
            .Select(s => s.SportId)
            .ToListAsync(cancellationToken);
        var missing = new[] { target.SportId, catalog.TenisId, catalog.PickleballId, catalog.FutbolId, catalog.RugbyId }
            .Except(enabled)
            .ToList();
        if (missing.Count == 0)
            return 0;

        var set = await DemoDataSeeder.SendAsync(
            services, new SetOrganizationSportsCommand(target.OrganizationId, enabled.Concat(missing).ToList()), cancellationToken);
        if (set.IsFailure)
            throw new InvalidOperationException($"the organization's sports were refused ({set.Error.Code}).");

        return missing.Count;
    }

    /// <summary>The demo complex (key <see cref="ComplexKey"/>), created with its courts when missing, and its courts by sport.</summary>
    private static async Task<(Guid ComplexId, Dictionary<Guid, List<Guid>> CourtsBySport, int CourtsCreated)> EnsureComplexAsync(
        ZonarHubDbContext context,
        ServiceProvider services,
        Guid organizationId,
        IReadOnlyDictionary<string, Guid> sports,
        CancellationToken cancellationToken)
    {
        var complexId = await context.Complexes.AsNoTracking()
            .Where(c => c.OrganizationId == organizationId && c.Key == ComplexKey)
            .Select(c => (Guid?)c.Id)
            .FirstOrDefaultAsync(cancellationToken);
        var courtsCreated = 0;
        if (complexId is null)
        {
            var saved = await DemoDataSeeder.SendAsync(services, new SaveComplexWithCourtsCommand(
                ComplexId: null,
                organizationId,
                ComplexName,
                "Av. Demo 1234, Buenos Aires",
                Courts.Select(court => new SaveCourtData(
                    null, court.Name, IsActive: true, SurfaceType: null, IsIndoor: false, [sports[court.SportKey]])).ToList(),
                DeleteCourtIds: [],
                Key: ComplexKey,
                Description: "Demo: complejo de ejemplo para los torneos multideporte."), cancellationToken);
            if (saved.IsFailure)
                throw new InvalidOperationException($"the complex '{ComplexName}' was refused ({saved.Error.Code}).");

            complexId = saved.Value.ComplexId;
            courtsCreated = saved.Value.CourtCount;
        }

        var courts = await context.CourtSports.AsNoTracking()
            .Join(context.Courts.AsNoTracking().Where(c => c.ComplexId == complexId && c.IsActive),
                sport => sport.CourtId, court => court.Id, (sport, court) => new { sport.SportId, court.Id, court.Name })
            .ToListAsync(cancellationToken);
        var bySport = courts
            .OrderBy(c => c.Name, StringComparer.Ordinal)
            .GroupBy(c => c.SportId)
            .ToDictionary(g => g.Key, g => g.Select(c => c.Id).ToList());

        return (complexId.Value, bySport, courtsCreated);
    }

    /// <summary>
    /// One past the highest demo number taken in the organization: any player's demo email (<c>demo+N@zonarhub.test</c>)
    /// or demo document (<c>9000NNNN</c>, see <see cref="DemoDataRoster.DocumentBase"/>), so a new demo player never takes a
    /// used email or document.
    /// </summary>
    private static async Task<int> NextPlayerNumberAsync(ZonarHubDbContext context, Guid organizationId, CancellationToken cancellationToken)
    {
        var players = await context.Players.AsNoTracking()
            .Where(p => p.OrganizationId == organizationId
                && ((p.Email != null && p.Email.StartsWith(DemoDataRoster.EmailPrefix) && p.Email.EndsWith(DemoDataRoster.EmailDomain))
                    || (p.DocumentId != null && p.DocumentId.StartsWith(DemoDocumentPrefix) && p.DocumentId.Length == 8)))
            .Select(p => new { p.Email, p.DocumentId })
            .ToListAsync(cancellationToken);

        static int Parse(string? text) =>
            int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var value) ? value : 0;

        int EmailNumber(string? email) =>
            email is not null && email.StartsWith(DemoDataRoster.EmailPrefix, StringComparison.Ordinal)
                && email.EndsWith(DemoDataRoster.EmailDomain, StringComparison.Ordinal)
                && email.Length > DemoDataRoster.EmailPrefix.Length + DemoDataRoster.EmailDomain.Length
                ? Parse(email[DemoDataRoster.EmailPrefix.Length..^DemoDataRoster.EmailDomain.Length])
                : 0;

        int DocumentNumber(string? document) =>
            document is { Length: 8 } && document.StartsWith(DemoDocumentPrefix, StringComparison.Ordinal)
                ? Parse(document) - DemoDataRoster.DocumentBase
                : 0;

        return players.Select(p => Math.Max(EmailNumber(p.Email), DocumentNumber(p.DocumentId))).DefaultIfEmpty(0).Max() + 1;
    }
}
