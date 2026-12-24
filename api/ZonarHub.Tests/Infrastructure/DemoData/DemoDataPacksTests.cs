using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using ZonarHub.Infrastructure.Persistence.Relational;
using ZonarHub.Infrastructure.Persistence.Relational.Rows;
using ZonarHub.Tests.Infrastructure.Persistence.Relational;

namespace ZonarHub.Tests.Infrastructure.DemoData;

/// <summary>The demo data packs step of <c>--migrate</c> (<c>DemoData:Packs</c>) against a real PostgreSQL database.</summary>
[Collection(PostgreSqlCollection.Name)]
public sealed class DemoDataPacksTests(PostgreSqlFixture fixture)
{
    private const string Slug = "torneo-demo-2026";
    private const string AdminEmail = "admin@bootstrap.test";
    private const string AdminPassword = "S3cret-Bootstrap-Pw";

    private static readonly Guid Male = Guid.Parse("a1000000-0000-0000-0000-000000000001");
    private static readonly Guid Female = Guid.Parse("a1000000-0000-0000-0000-000000000002");
    private static readonly Guid Mixed = Guid.Parse("a1000000-0000-0000-0000-000000000003");
    private static readonly Guid Fourth = Guid.Parse("b1000000-0000-0000-0000-000000000004");
    private static readonly Guid Fifth = Guid.Parse("b1000000-0000-0000-0000-000000000005");
    private static readonly Guid Sixth = Guid.Parse("b1000000-0000-0000-0000-000000000006");
    private static readonly Guid Seventh = Guid.Parse("b1000000-0000-0000-0000-000000000007");
    private static readonly Guid Single = Guid.Parse("550e8400-e29b-41d4-a716-446655440001");
    private static readonly Guid Doubles = Guid.Parse("550e8400-e29b-41d4-a716-446655440002");
    private static readonly Guid Teams = Guid.Parse("550e8400-e29b-41d4-a716-446655440003");
    private static readonly Guid Padel = Guid.Parse("1c65fdf8-76fc-4a91-a2b5-1d70791bfde1");
    private static readonly Guid Tenis = Guid.Parse("f57e77a7-24ba-4fd3-a0d3-0b89df6222d2");
    private static readonly Guid Futbol = Guid.Parse("293aabec-31db-4f5a-9e22-8eb218f4d11a");
    private static readonly Guid Rugby = Guid.Parse("725d42b7-2298-4f55-acf4-4ab99f910fd2");
    private static readonly Guid Pickleball = Guid.Parse("0f4f3d79-7e34-4df2-ae2f-93986db2b09c");

    private const string Migrated = "Database migration completed with PostgreSql: 0 migration(s) applied.";
    private const string AdminExists = "System admin bootstrap: the user from Bootstrap:SystemAdmin:Email already exists; nothing changed.";
    private const string PadelSeeded =
        "Demo data: seeded the tournament from DemoData:TournamentSlug with 28 player(s) and 13 registration(s): " +
        "6 confirmed (4 seeded), 4 pending, 2 waitlisted, 1 cancelled; 1 for gender review.";
    private const string PadelAlreadySeeded =
        "Demo data: the organization of the tournament from DemoData:TournamentSlug already has demo players; nothing changed.";
    private const string MultisportSeeded =
        "Demo data pack 'multisport': enabled 5 sport(s), created the complex 'Complejo Demo Multideporte' with 6 court(s), " +
        "created 4 tournament(s); " +
        "Demo Tenis Singles: 9 player(s) and 7 registration(s): 4 confirmed (4 seeded), 2 pending, 1 waitlisted, 0 cancelled; 0 for gender review; " +
        "Demo Pickleball Dobles Mixto: 14 player(s) and 6 registration(s): 3 confirmed (3 seeded), 2 pending, 1 waitlisted, 0 cancelled; 0 for gender review; " +
        "Demo Fútbol 5 Libre: 36 player(s) and 6 registration(s): 3 confirmed (3 seeded), 2 pending, 1 waitlisted, 0 cancelled; 0 for gender review; " +
        "Demo Rugby Seven: 28 player(s) and 4 registration(s): 2 confirmed (2 seeded), 1 pending, 1 waitlisted, 0 cancelled; 0 for gender review; " +
        "6 spare player(s) for the tournament from DemoData:TournamentSlug.";
    private const string MultisportAlreadySeeded =
        "Demo data pack 'multisport': the organization of the tournament from DemoData:TournamentSlug already has it; nothing changed.";

    [Fact]
    public async Task Run_WithTheMultisportPack_SeedsItOnce_AfterTheTournamentSeeding()
    {
        var db = await MigratedWithAdminAsync();
        var padel = await AddTournamentAsync(db);
        await EnableSportsAsync(db, padel.OrganizationId, Padel);
        var expected = MultisportSeeded.Replace("enabled 5 sport(s)", "enabled 4 sport(s)", StringComparison.Ordinal);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        var first = await RunAsync(Configuration(db, Slug, "multisport"));
        var second = await RunAsync(Configuration(db, Slug, "multisport"));

        Assert.Equal((0, Lines(Migrated, AdminExists, PadelSeeded, expected), ""), first);
        Assert.Equal((0, Lines(Migrated, AdminExists, PadelAlreadySeeded, MultisportAlreadySeeded), ""), second);

        await using var context = PostgreSqlFixture.CreateContext(db);
        var organization = padel.OrganizationId;
        Assert.Equal(
            new[] { Padel, Tenis, Futbol, Rugby, Pickleball }.Order(),
            (await context.OrganizationSports.Where(s => s.OrganizationId == organization).Select(s => s.SportId).ToListAsync()).Order());

        var complex = await context.Complexes.SingleAsync();
        Assert.Equal((organization, "demo-multisport", "Complejo Demo Multideporte"), (complex.OrganizationId, complex.Key, complex.Name));
        var courtSports = await context.CourtSports.Join(context.Courts, s => s.CourtId, c => c.Id, (s, c) => new { s.SportId, c.Id, c.ComplexId })
            .ToListAsync();
        Assert.Equal(6, courtSports.Count);
        Assert.All(courtSports, c => Assert.Equal(complex.Id, c.ComplexId));

        var tournaments = await context.Tournaments.Where(t => t.Id != padel.Id).OrderBy(t => t.Key).ToListAsync();
        Assert.Equal(
            new (string, string, Guid, Guid, Guid?, Guid?, int, int)[]
            {
                ("demo-multisport-futbol", "Demo Fútbol 5 Libre", Futbol, Teams, (Guid?)null, (Guid?)null, 0, 8),
                ("demo-multisport-pickleball", "Demo Pickleball Dobles Mixto", Pickleball, Doubles, Mixed, Sixth, 1, 8),
                ("demo-multisport-rugby", "Demo Rugby Seven", Rugby, Teams, Male, null, 0, 6),
                ("demo-multisport-tenis", "Demo Tenis Singles", Tenis, Single, Male, Fifth, 1, 8),
            },
            tournaments.Select(t => (t.Key!, t.Name, t.SportId, t.ModalityId!.Value, t.GenderId, t.CategoryId, t.CategoryTolerance, t.MaxPairs!.Value)));
        Assert.All(tournaments, t =>
        {
            Assert.Equal(organization, t.OrganizationId);
            Assert.True(t.IsPublic && t.IsActive && !t.RegistrationsClosed);
            Assert.NotNull(t.PublicSlug);
            Assert.Equal((today, today.AddDays(20)), (t.RegistrationStartDate, t.RegistrationEndDate));
            Assert.Equal((today.AddDays(27), today.AddDays(28)), (t.StartDate, t.EndDate));
            Assert.Equal(complex.Id, t.ComplexId);
            Assert.Equal(
                courtSports.Where(c => c.SportId == t.SportId).Select(c => c.Id).Order(),
                t.SelectedCourtIds.Order());
        });

        // Player numbers continue after the tournament seeding's 28: 93 more, some without email.
        var players = await context.Players.AsNoTracking().ToListAsync();
        Assert.Equal(121, players.Count);
        Assert.Equal(
            Enumerable.Range(1, 121).Select(n => (90_000_000 + n).ToString(System.Globalization.CultureInfo.InvariantCulture)),
            players.Select(p => p.DocumentId!).Order(StringComparer.Ordinal));
        Assert.All(players, p =>
        {
            Assert.EndsWith(" (Demo)", p.LastName, StringComparison.Ordinal);
            Assert.True(p.Email is null || p.Email == $"demo+{int.Parse(p.DocumentId!, System.Globalization.CultureInfo.InvariantCulture) - 90_000_000}@zonarhub.test");
        });
        Assert.Equal(23, players.Count(p => p.Email is null));
        Assert.Equal(players.Count, players.Select(p => (p.FirstName, p.LastName)).Distinct().Count());

        var registrations = await context.TournamentRegistrations.AsNoTracking().ToListAsync();
        var participants = await context.TournamentRegistrationParticipants.AsNoTracking().ToListAsync();
        Dictionary<string, int> Statuses(Guid tournamentId) => registrations.Where(r => r.TournamentId == tournamentId)
            .GroupBy(r => r.Status).OrderBy(g => g.Key).ToDictionary(g => g.Key, g => g.Count());
        var byKey = tournaments.ToDictionary(t => t.Key!, t => t.Id);
        Assert.Equal(new Dictionary<string, int> { ["confirmed"] = 4, ["pending"] = 2, ["waitlisted"] = 1 }, Statuses(byKey["demo-multisport-tenis"]));
        Assert.Equal(new Dictionary<string, int> { ["confirmed"] = 3, ["pending"] = 2, ["waitlisted"] = 1 }, Statuses(byKey["demo-multisport-pickleball"]));
        Assert.Equal(new Dictionary<string, int> { ["confirmed"] = 3, ["pending"] = 2, ["waitlisted"] = 1 }, Statuses(byKey["demo-multisport-futbol"]));
        Assert.Equal(new Dictionary<string, int> { ["confirmed"] = 2, ["pending"] = 1, ["waitlisted"] = 1 }, Statuses(byKey["demo-multisport-rugby"]));

        // Each team is one registration whose players fill its slots, named in the notes.
        var futbolTeams = registrations.Where(r => r.TournamentId == byKey["demo-multisport-futbol"]).ToList();
        Assert.All(futbolTeams, r => Assert.Equal(6, participants.Count(p => p.RegistrationId == r.Id)));
        Assert.Contains(futbolTeams, r => r.Notes == "Demo: equipo Los Halcones");
        Assert.All(registrations.Where(r => r.TournamentId == byKey["demo-multisport-rugby"]),
            r => Assert.Equal(7, participants.Count(p => p.RegistrationId == r.Id)));
        // The contact is the first player with an email; only the tenis player without one leaves a registration without contact.
        Assert.Single(registrations, r => r.ContactEmail is null);

        // The category tolerance admits a neighbouring category: a tenis player of 4ª and a pickleball player of 7ª.
        var playersById = players.ToDictionary(p => p.Id);
        Assert.Contains(participants, p => p.TournamentId == byKey["demo-multisport-tenis"] && playersById[p.PlayerId].CategoryId == Fourth);
        Assert.Contains(participants, p => p.TournamentId == byKey["demo-multisport-pickleball"] && playersById[p.PlayerId].CategoryId == Seventh);

        // Six spare players of the padel tournament: its gender and category, with emails, not registered anywhere.
        var registered = participants.Select(p => p.PlayerId).ToHashSet();
        var spares = players.Where(p => int.Parse(p.DocumentId!, System.Globalization.CultureInfo.InvariantCulture) > 90_000_115).ToList();
        Assert.Equal(6, spares.Count);
        Assert.All(spares, p =>
        {
            Assert.Equal((Male, Seventh), (p.GenderId!.Value, p.CategoryId!.Value));
            Assert.NotNull(p.Email);
            Assert.DoesNotContain(p.Id, registered);
        });
    }

    [Fact]
    public async Task Run_ReadsThePackList_IgnoringCaseSpacesAndRepeats_AndReportsAnUnknownPack()
    {
        var db = await MigratedWithAdminAsync();
        await AddTournamentAsync(db);

        var (exitCode, output, error) = await RunAsync(Configuration(db, Slug, " Multisport , sports-day,, multisport "));

        Assert.Equal((0, "Demo data pack 'sports-day' from DemoData:Packs is unknown; ignored."), (exitCode, error));
        Assert.Equal(Lines(Migrated, AdminExists, PadelSeeded, MultisportSeeded), output);
    }

    [Fact]
    public async Task Run_WithOnlyUnknownPacks_WritesNothing()
    {
        var db = await MigratedWithAdminAsync();
        await AddTournamentAsync(db);
        await AddPlayerAsync(db, (await TournamentAsync(db)).OrganizationId, "demo+1@zonarhub.test", "90000001");

        var result = await RunAsync(Configuration(db, Slug, "sports-day"));

        Assert.Equal(
            (0, Lines(Migrated, AdminExists, PadelAlreadySeeded), "Demo data pack 'sports-day' from DemoData:Packs is unknown; ignored."),
            result);
        await using var context = PostgreSqlFixture.CreateContext(db);
        Assert.Equal(1, await context.Tournaments.CountAsync());
        Assert.Equal(1, await context.Players.CountAsync());
    }

    [Fact]
    public async Task Run_WhenTheOrganizationHasAPackTournament_LeavesThePackAlone()
    {
        var db = await MigratedWithAdminAsync();
        var padel = await AddTournamentAsync(db);
        await using (var context = PostgreSqlFixture.CreateContext(db))
        {
            var marker = TestRows.Tournament(padel.OrganizationId, []);
            marker.Key = "demo-multisport-tenis";
            context.Tournaments.Add(marker);
            await context.SaveChangesAsync();
        }

        var result = await RunAsync(Configuration(db, Slug, "multisport"));

        Assert.Equal((0, Lines(Migrated, AdminExists, PadelSeeded, MultisportAlreadySeeded), ""), result);
        await using var check = PostgreSqlFixture.CreateContext(db);
        Assert.Equal(2, await check.Tournaments.CountAsync());
        Assert.False(await check.Complexes.AnyAsync());
        Assert.False(await check.OrganizationSports.AnyAsync());
    }

    [Fact]
    public async Task Run_WithPacksButNoSlug_SkipsAndNamesBothSettings()
    {
        var db = await MigratedWithAdminAsync();
        await AddTournamentAsync(db);

        var result = await RunAsync(Configuration(db, null, "multisport"));

        Assert.Equal(
            (0, Lines(Migrated, AdminExists),
                "Demo data packs skipped: DemoData:Packs needs DemoData:TournamentSlug to name the organization."),
            result);
        await AssertOnlyThePadelTournamentAsync(db);
    }

    [Fact]
    public async Task Run_WithPacksAndAnUnknownSlug_SkipsEachPack()
    {
        var db = await MigratedWithAdminAsync();
        await AddTournamentAsync(db);

        var result = await RunAsync(Configuration(db, "otro-torneo", "multisport"));

        Assert.Equal(
            (0, Lines(Migrated, AdminExists), Lines(
                "Demo data skipped: no tournament has the public slug 'otro-torneo' from DemoData:TournamentSlug.",
                "Demo data pack 'multisport' skipped: no tournament has the public slug 'otro-torneo' from DemoData:TournamentSlug.")),
            result);
        await AssertOnlyThePadelTournamentAsync(db);
    }

    [Fact]
    public async Task Run_WithoutASystemAdministrator_SkipsThePackWithoutFailing()
    {
        var db = await fixture.CreateEmptyDatabaseAsync();
        await RunAsync(Configuration(db, null, null, withAdmin: false));
        await AddTournamentAsync(db);

        var (exitCode, _, error) = await RunAsync(Configuration(db, Slug, "multisport", withAdmin: false));

        Assert.Equal(0, exitCode);
        Assert.EndsWith(
            "Demo data pack 'multisport' skipped: no active system administrator exists to act as; set Bootstrap:SystemAdmin:Email so the bootstrap creates one.",
            error, StringComparison.Ordinal);
        await AssertOnlyThePadelTournamentAsync(db);
    }

    [Fact]
    public async Task Run_WhenACatalogSportIsMissing_ReportsTheFailure_WithoutFailingTheMigration()
    {
        var db = await MigratedWithAdminAsync();
        await AddTournamentAsync(db);
        await using (var context = PostgreSqlFixture.CreateContext(db))
        {
            await context.Sports.Where(s => s.Key == "rugby").ExecuteUpdateAsync(s => s.SetProperty(x => x.IsActive, false));
        }

        var result = await RunAsync(Configuration(db, Slug, "multisport"));

        Assert.Equal(
            (0, Lines(Migrated, AdminExists, PadelSeeded),
                "Demo data pack 'multisport' from DemoData:Packs failed: the sport 'rugby' is missing or inactive in the catalog."),
            result);
        await AssertOnlyThePadelTournamentAsync(db);
    }

    [Fact]
    public async Task Run_WhenAPlayerIsRefusedHalfway_ReportsIt_AndNeverRepeatsThePack()
    {
        var db = await MigratedWithAdminAsync();
        var padel = await AddTournamentAsync(db);
        // A real player with demo numbers: the tournament seeding stops at its marker, and the pack numbers after them.
        await AddPlayerAsync(db, padel.OrganizationId, "demo+1@zonarhub.test", "90000007");
        await using (var context = PostgreSqlFixture.CreateContext(db))
        {
            // Men can still play tournaments but no longer be players: the pack's first player is refused.
            await context.Genders.Where(g => g.Key == "male").ExecuteUpdateAsync(g => g.SetProperty(x => x.AppliesToPlayers, false));
        }

        var first = await RunAsync(Configuration(db, Slug, "multisport"));
        var second = await RunAsync(Configuration(db, Slug, "multisport"));

        Assert.Equal(
            (0, Lines(Migrated, AdminExists, PadelAlreadySeeded),
                "Demo data pack 'multisport' from DemoData:Packs failed: the player demo+8@zonarhub.test was refused (players.gender_not_allowed)."),
            first);
        Assert.Equal((0, Lines(Migrated, AdminExists, PadelAlreadySeeded, MultisportAlreadySeeded), ""), second);
        await using var check = PostgreSqlFixture.CreateContext(db);
        Assert.Equal(5, await check.Tournaments.CountAsync());
        Assert.Equal(1, await check.Players.CountAsync());
        Assert.Equal(5, await check.OrganizationSports.CountAsync());
    }

    private async Task<string> MigratedWithAdminAsync()
    {
        var db = await fixture.CreateEmptyDatabaseAsync();
        await RunAsync(Configuration(db, null, null));
        return db;
    }

    /// <summary>A public men's doubles padel tournament of the 7ª category, like the owner's current one.</summary>
    private static async Task<TournamentRow> AddTournamentAsync(string db)
    {
        await using var context = PostgreSqlFixture.CreateContext(db);
        var tenant = TestRows.Tenant("demo");
        var organization = TestRows.Organization();
        organization.TenantId = tenant.Id;
        var tournament = TestRows.Tournament(organization.Id, []);
        tournament.PublicSlug = Slug;
        tournament.IsPublic = true;
        tournament.MaxPairs = 16;
        tournament.GenderId = Male;
        tournament.CategoryId = Seventh;
        tournament.ModalityId = Doubles;
        context.AddRange(tenant, organization, tournament);
        await context.SaveChangesAsync();
        return tournament;
    }

    private static async Task<TournamentRow> TournamentAsync(string db)
    {
        await using var context = PostgreSqlFixture.CreateContext(db);
        return await context.Tournaments.AsNoTracking().SingleAsync(t => t.PublicSlug == Slug);
    }

    private static async Task EnableSportsAsync(string db, Guid organizationId, params Guid[] sportIds)
    {
        await using var context = PostgreSqlFixture.CreateContext(db);
        context.OrganizationSports.AddRange(sportIds.Select(id =>
            new OrganizationSportRow { OrganizationId = organizationId, SportId = id, CreatedAtUtc = DateTime.UtcNow }));
        await context.SaveChangesAsync();
    }

    private static async Task AddPlayerAsync(string db, Guid organizationId, string email, string document)
    {
        await using var context = PostgreSqlFixture.CreateContext(db);
        context.Players.Add(new PlayerRow
        {
            Id = Guid.NewGuid(),
            OrganizationId = organizationId,
            FirstName = "Real",
            LastName = "Player",
            Email = email,
            DocumentId = document,
            GenderId = Male,
            CategoryId = Seventh,
            IsActive = true,
            CreatedAtUtc = DateTime.UtcNow,
            UpdatedAtUtc = DateTime.UtcNow,
        });
        await context.SaveChangesAsync();
    }

    private static async Task AssertOnlyThePadelTournamentAsync(string db)
    {
        await using var context = PostgreSqlFixture.CreateContext(db);
        Assert.Equal(1, await context.Tournaments.CountAsync());
        Assert.False(await context.Complexes.AnyAsync());
        Assert.False(await context.OrganizationSports.AnyAsync());
    }

    private static string Lines(params string[] lines) => string.Join(Environment.NewLine, lines);

    private static IConfiguration Configuration(string connectionString, string? slug, string? packs, bool withAdmin = true) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Persistence:Provider"] = "PostgreSql",
                ["ConnectionStrings:ZonarHub"] = connectionString,
                ["Bootstrap:SystemAdmin:Email"] = withAdmin ? AdminEmail : null,
                ["Bootstrap:SystemAdmin:Password"] = withAdmin ? AdminPassword : null,
                ["DemoData:TournamentSlug"] = slug,
                ["DemoData:Packs"] = packs,
            })
            .Build();

    private static async Task<(int ExitCode, string Output, string Error)> RunAsync(IConfiguration configuration)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = await DatabaseMigrationCommand.RunAsync(configuration, output, error, CancellationToken.None);

        return (exitCode, output.ToString().TrimEnd(), error.ToString().TrimEnd());
    }
}
