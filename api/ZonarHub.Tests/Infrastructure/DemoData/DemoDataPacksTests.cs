using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using ZonarHub.Application.Features.TournamentDraws;
using ZonarHub.Application.Features.TournamentDraws.Get;
using ZonarHub.Infrastructure.DemoData;
using ZonarHub.Infrastructure.Persistence.Relational;
using ZonarHub.Infrastructure.Persistence.Relational.Rows;
using ZonarHub.Tests.Infrastructure.Persistence.Relational;

namespace ZonarHub.Tests.Infrastructure.DemoData;

/// <summary>The demo data packs step of <c>--migrate</c> (<c>DemoData:Packs</c>) against a real PostgreSQL database.</summary>
[Collection(PostgreSqlCollection.Name)]
public sealed class DemoDataPacksTests(PostgreSqlFixture fixture) : IAsyncLifetime
{
    internal const string Slug = "torneo-demo-2026";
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

    internal const string Migrated = "Database migration completed with PostgreSql: 0 migration(s) applied.";
    internal const string AdminExists = "System admin bootstrap: the user from Bootstrap:SystemAdmin:Email already exists; nothing changed.";
    internal const string PadelSeeded =
        "Demo data: seeded the tournament from DemoData:TournamentSlug with 28 player(s) and 13 registration(s): " +
        "6 confirmed (4 seeded), 4 pending, 2 waitlisted, 1 cancelled; 1 for gender review.";
    private const string PadelAlreadySeeded =
        "Demo data: the organization of the tournament from DemoData:TournamentSlug already has demo players; nothing changed.";
    internal const string MultisportSeeded =
        "Demo data pack 'multisport': enabled 5 sport(s), created the complex 'Complejo Demo Multideporte' with 6 court(s), " +
        "created 4 tournament(s); " +
        "Demo Tenis Singles: 9 player(s) and 7 registration(s): 4 confirmed (4 seeded), 2 pending, 1 waitlisted, 0 cancelled; 0 for gender review; " +
        "Demo Pickleball Dobles Mixto: 14 player(s) and 6 registration(s): 3 confirmed (3 seeded), 2 pending, 1 waitlisted, 0 cancelled; 0 for gender review; " +
        "Demo Fútbol 5 Libre: 36 player(s) and 6 registration(s): 3 confirmed (3 seeded), 2 pending, 1 waitlisted, 0 cancelled; 0 for gender review; " +
        "Demo Rugby Seven: 28 player(s) and 4 registration(s): 2 confirmed (2 seeded), 1 pending, 1 waitlisted, 0 cancelled; 0 for gender review; " +
        "6 spare player(s) for the tournament from DemoData:TournamentSlug.";
    private const string MultisportAlreadySeeded =
        "Demo data pack 'multisport': the organization of the tournament from DemoData:TournamentSlug already has it; nothing changed.";
    private const string TeamsConverted =
        "Demo data pack 'teams': " +
        "Demo Fútbol 5 Libre: member limits set to 5 to 10, 6 registration(s) converted to teams: 3 confirmed (3 seeded), 2 pending, 1 waitlisted; " +
        "Demo Rugby Seven: member limits set to 7 to 12, 4 registration(s) converted to teams: 2 confirmed (2 seeded), 1 pending, 1 waitlisted.";
    private const string TeamsAlreadyConverted =
        "Demo data pack 'teams': nothing changed in the demo team tournaments.";
    private const string DemoTeamNotes = "Demo: equipo de ejemplo";

    private readonly DemoDatabases _databases = new(fixture);

    public Task InitializeAsync() => Task.CompletedTask;

    public Task DisposeAsync() => _databases.ClearPoolsAsync();

    internal static string FutbolDrawn(string pack) =>
        $"Demo data pack '{pack}': Demo Fútbol 5 Libre: published a round-robin goals draw of 3 team(s) with 2 result(s), " +
        "3-1 and 1-1; 1 match(es) left to play.";

    private static string FutbolDrawWaits(string pack, int teams, int players) =>
        $"Demo data pack '{pack}': Demo Fútbol 5 Libre: the demo draw waits for 3 or more confirmed registrations, all of " +
        $"teams (it has {teams} of teams and {players} of players); nothing changed.";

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

        Assert.Equal((0, Lines(Migrated, AdminExists, PadelSeeded, expected, FutbolDrawn("multisport")), ""), first);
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

        // Each team is a real demo team of the sport, made of the registration's players with the first one captain, and
        // registered by its id; its name is also in the registration's notes.
        var futbolTeams = registrations.Where(r => r.TournamentId == byKey["demo-multisport-futbol"]).ToList();
        Assert.All(futbolTeams, r => Assert.Equal(6, participants.Count(p => p.RegistrationId == r.Id)));
        Assert.Contains(futbolTeams, r => r.Notes == "Demo: equipo Los Halcones");
        Assert.All(registrations.Where(r => r.TournamentId == byKey["demo-multisport-rugby"]),
            r => Assert.Equal(7, participants.Count(p => p.RegistrationId == r.Id)));
        var teams = await context.Teams.AsNoTracking().ToListAsync();
        var teamMembers = await context.TeamMembers.AsNoTracking().ToListAsync();
        Assert.Equal(
            ["Atlético Barrio", "Club Scrum", "Deportivo Esquina", "La Pelota Cansada", "Los Halcones", "Los Tackles", "Los Toros", "Pumitas del Sur", "Real Potrero", "Unidos FC"],
            teams.Select(t => t.Name).Order(StringComparer.Ordinal));
        Assert.All(teams, t => Assert.Equal((organization, "active", true, DemoTeamNotes), (t.OrganizationId, t.Status, t.IsActive, t.Notes)));
        var teamRegistrations = registrations
            .Where(r => r.TournamentId == byKey["demo-multisport-futbol"] || r.TournamentId == byKey["demo-multisport-rugby"])
            .ToList();
        Assert.Equal(10, teamRegistrations.Select(r => r.TeamId).Distinct().Count());
        foreach (var registration in teamRegistrations)
        {
            var team = teams.Single(t => t.Id == registration.TeamId);
            Assert.Equal($"Demo: equipo {team.Name}", registration.Notes);
            Assert.Equal(tournaments.Single(t => t.Id == registration.TournamentId).SportId, team.SportId);
            var slots = participants.Where(p => p.RegistrationId == registration.Id).OrderBy(p => p.SlotNumber).Select(p => p.PlayerId).ToList();
            Assert.Equal(slots, teamMembers.Where(m => m.TeamId == team.Id).OrderBy(m => m.Position).Select(m => m.PlayerId));
            Assert.Equal(slots[0], team.CaptainPlayerId);
        }

        Assert.All(registrations.Except(teamRegistrations), r => Assert.Null(r.TeamId));
        Assert.Equal(
            new (int?, int?)[] { (5, 10), (null, null), (7, 12), (null, null) },
            tournaments.Select(t => (t.TeamMinMembers, t.TeamMaxMembers)));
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
        Assert.Equal(Lines(Migrated, AdminExists, PadelSeeded, MultisportSeeded, FutbolDrawn("multisport")), output);
    }

    [Fact]
    public async Task Run_WithTheMultisportPack_PublishesAFutbolGoalsDraw_WithAWinADrawAndAMatchToPlay()
    {
        var db = await MigratedWithAdminAsync();
        await AddTournamentAsync(db);

        Assert.Equal(0, (await RunAsync(Configuration(db, Slug, "multisport"))).ExitCode);

        await using var context = PostgreSqlFixture.CreateContext(db);
        var futbol = await context.Tournaments.AsNoTracking().SingleAsync(t => t.Key == "demo-multisport-futbol");
        // Only the futbol demo tournament gets a draw.
        Assert.Equal([futbol.Id], await context.TournamentDraws.Select(d => d.TournamentId).ToListAsync());
        var confirmed = await context.TournamentRegistrations.AsNoTracking()
            .Where(r => r.TournamentId == futbol.Id && r.Status == "confirmed")
            .Join(context.Teams, r => r.TeamId, t => t.Id, (r, t) => new { r.Id, t.Name })
            .ToListAsync();
        Assert.Equal(3, confirmed.Count);

        var draw = await DrawAsync(db, futbol.Id);

        Assert.Equal(("published", "roundRobin", "team", "goals"), (draw.Status, draw.Format, draw.ParticipationFormat, draw.Options.Scoring.Kind));
        Assert.NotNull(draw.PublishedAt);
        Assert.Equal(
            confirmed.Select(c => (c.Id, c.Name)).Order(),
            draw.Participants.Select(p => (p.RegistrationId!.Value, p.DisplayName)).Order());
        var matches = draw.Phases.Single().Rounds.OrderBy(r => r.Number).SelectMany(r => r.Matches.OrderBy(m => m.Number)).ToList();
        Assert.Equal(3, matches.Count);
        Assert.Equal(
            ("completed", "home", new GoalScoreBody(3, 1)),
            (matches[0].Result!.Status, matches[0].Result!.WinnerSide, matches[0].Result!.Goals!));
        Assert.Equal(
            ("completed", (string?)null, new GoalScoreBody(1, 1)),
            (matches[1].Result!.Status, matches[1].Result!.WinnerSide, matches[1].Result!.Goals!));
        Assert.Null(matches[2].Result);

        // 3-1-0 points: the winner 3, the two teams of the draw 1 each.
        var standings = draw.Phases.Single().Groups.Single().Standings;
        Assert.Equal(5, standings.Sum(s => s.Points));
        Assert.Equal(2, standings.Sum(s => s.Drawn));
        Assert.Equal((6, 6), (standings.Sum(s => s.GoalsFor!.Value), standings.Sum(s => s.GoalsAgainst!.Value)));
        Assert.Equal(3, draw.Statistics.Count);
    }

    [Fact]
    public async Task Run_WhenTheFutbolDemoTournamentAlreadyHasADraw_LeavesIt()
    {
        var db = await MigratedWithAdminAsync();
        await AddTournamentAsync(db);
        Assert.Equal(0, (await RunAsync(Configuration(db, Slug, "multisport"))).ExitCode);
        TournamentDrawRow before;
        await using (var context = PostgreSqlFixture.CreateContext(db))
        {
            // The organizer's own draft, without results.
            await context.TournamentDrawMatchResults.ExecuteDeleteAsync();
            await context.TournamentDraws.ExecuteUpdateAsync(d => d
                .SetProperty(x => x.Status, "draft")
                .SetProperty(x => x.PublishedAtUtc, (DateTime?)null));
            before = await context.TournamentDraws.AsNoTracking().SingleAsync();
        }

        var result = await RunAsync(Configuration(db, Slug, "multisport, teams"));

        Assert.Equal((0, Lines(Migrated, AdminExists, PadelAlreadySeeded, MultisportAlreadySeeded, TeamsAlreadyConverted), ""), result);
        await using var check = PostgreSqlFixture.CreateContext(db);
        var after = await check.TournamentDraws.AsNoTracking().SingleAsync();
        Assert.Equal((before.Id, "draft", before.Revision, before.UpdatedAtUtc), (after.Id, after.Status, after.Revision, after.UpdatedAtUtc));
        Assert.False(await check.TournamentDrawMatchResults.AnyAsync());
    }

    [Fact]
    public async Task Run_WhenTheFutbolDemoTournamentHasFewerThanThreeConfirmedTeams_DrawsNothing()
    {
        var db = await MigratedWithAdminAsync();
        await AddTournamentAsync(db);
        Assert.Equal(0, (await RunAsync(Configuration(db, Slug, "multisport"))).ExitCode);
        await using (var context = PostgreSqlFixture.CreateContext(db))
        {
            await DeleteDrawsAsync(context);
            var futbol = await context.Tournaments.Where(t => t.Key == "demo-multisport-futbol").Select(t => t.Id).SingleAsync();
            var cancelled = await context.TournamentRegistrations
                .Where(r => r.TournamentId == futbol && r.Status == "confirmed")
                .OrderBy(r => r.CreatedAtUtc)
                .Select(r => r.Id)
                .FirstAsync();
            await context.TournamentRegistrations.Where(r => r.Id == cancelled)
                .ExecuteUpdateAsync(r => r.SetProperty(x => x.Status, "cancelled").SetProperty(x => x.SeedRank, (int?)null));
        }

        var first = await RunAsync(Configuration(db, Slug, "multisport"));
        var second = await RunAsync(Configuration(db, Slug, "multisport"));

        var expected = (0, Lines(Migrated, AdminExists, PadelAlreadySeeded, MultisportAlreadySeeded, FutbolDrawWaits("multisport", 2, 0)), "");
        Assert.Equal(expected, first);
        Assert.Equal(expected, second);
        await using var check = PostgreSqlFixture.CreateContext(db);
        Assert.False(await check.TournamentDraws.AnyAsync());
    }

    [Fact]
    public async Task Run_WithTheMultisportAndTeamsPacks_OnProduction_DrawsTheFutbolDemoAfterTheTeamsConversion()
    {
        var db = await LegacyMultisportAsync();

        var first = await RunAsync(Configuration(db, Slug, "multisport,teams"));
        var second = await RunAsync(Configuration(db, Slug, "multisport,teams"));

        // The multisport step finds the old registrations of players and waits; the teams pack converts them and draws.
        Assert.Equal(
            (0, Lines(Migrated, AdminExists, PadelAlreadySeeded, MultisportAlreadySeeded, FutbolDrawWaits("multisport", 0, 3),
                TeamsConverted, FutbolDrawn("teams")), ""),
            first);
        Assert.Equal((0, Lines(Migrated, AdminExists, PadelAlreadySeeded, MultisportAlreadySeeded, TeamsAlreadyConverted), ""), second);

        await using var context = PostgreSqlFixture.CreateContext(db);
        var futbol = await context.Tournaments.AsNoTracking().SingleAsync(t => t.Key == "demo-multisport-futbol");
        var teamRegistrations = await context.TournamentRegistrations.AsNoTracking()
            .Where(r => r.TournamentId == futbol.Id && r.Status == "confirmed" && r.TeamId != null)
            .Select(r => r.Id)
            .ToListAsync();
        var draw = await DrawAsync(db, futbol.Id);
        Assert.Equal("published", draw.Status);
        Assert.Equal(teamRegistrations.Order(), draw.Participants.Select(p => p.RegistrationId!.Value).Order());
        Assert.Equal(2, draw.Phases.Single().Rounds.SelectMany(r => r.Matches).Count(m => m.Result is not null));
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
        var db = await _databases.CreateEmptyAsync();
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
        Assert.Equal(
            (0, Lines(Migrated, AdminExists, PadelAlreadySeeded, MultisportAlreadySeeded, FutbolDrawWaits("multisport", 0, 0)), ""),
            second);
        await using var check = PostgreSqlFixture.CreateContext(db);
        Assert.Equal(5, await check.Tournaments.CountAsync());
        Assert.Equal(1, await check.Players.CountAsync());
        Assert.Equal(5, await check.OrganizationSports.CountAsync());
    }

    [Fact]
    public async Task Run_WithTheTeamsPack_TurnsTheOldTeamRegistrationsIntoTeams_KeepingStatusesAndSeeds_Once()
    {
        // "Los Halcones" was created by a run that stopped halfway: the pack reuses it.
        var db = await LegacyMultisportAsync("Los Halcones");
        var legacy = await LegacyRegistrationsAsync(db);
        Guid halcones;
        await using (var before = PostgreSqlFixture.CreateContext(db))
            halcones = await before.Teams.Where(t => t.Name == "Los Halcones").Select(t => t.Id).SingleAsync();
        Assert.Equal(10, legacy.Count);
        Assert.Equal(5, legacy.Values.Count(l => l.SeedRank is not null));

        var first = await RunAsync(Configuration(db, Slug, "teams"));
        var second = await RunAsync(Configuration(db, Slug, " Teams "));

        Assert.Equal((0, Lines(Migrated, AdminExists, PadelAlreadySeeded, TeamsConverted, FutbolDrawn("teams")), ""), first);
        Assert.Equal((0, Lines(Migrated, AdminExists, PadelAlreadySeeded, TeamsAlreadyConverted), ""), second);

        await using var context = PostgreSqlFixture.CreateContext(db);
        var tournaments = await context.Tournaments.AsNoTracking().Where(t => t.ModalityId == Teams).OrderBy(t => t.Key).ToListAsync();
        Assert.Equal(new (int?, int?)[] { (5, 10), (7, 12) }, tournaments.Select(t => (t.TeamMinMembers, t.TeamMaxMembers)));
        var tournamentIds = tournaments.Select(t => t.Id).ToList();
        var registrations = await context.TournamentRegistrations.AsNoTracking()
            .Where(r => tournamentIds.Contains(r.TournamentId))
            .OrderBy(r => r.CreatedAtUtc)
            .ToListAsync();
        var participants = await context.TournamentRegistrationParticipants.AsNoTracking().ToListAsync();
        var teams = await context.Teams.AsNoTracking().ToListAsync();
        var members = await context.TeamMembers.AsNoTracking().ToListAsync();
        List<Guid> Slots(Guid registrationId) =>
            participants.Where(p => p.RegistrationId == registrationId).OrderBy(p => p.SlotNumber).Select(p => p.PlayerId).ToList();

        // The old registrations are cancelled, without seed; the second run wrote nothing more.
        Assert.Equal(20, registrations.Count);
        var cancelled = registrations.Where(r => r.TeamId is null).ToList();
        Assert.Equal(legacy.Values.Select(l => l.Id).Order(), cancelled.Select(r => r.Id).Order());
        Assert.All(cancelled, r => Assert.Equal(("cancelled", (int?)null), (r.Status, r.SeedRank)));

        // Each team has the old registration's players (first one captain) and its registration keeps the old status, seed,
        // contact, notes and name consent, in the same order.
        Assert.Equal(10, teams.Count);
        Assert.Contains(teams, t => t.Id == halcones);
        var converted = registrations.Where(r => r.TeamId is not null).ToList();
        Assert.Equal(legacy.OrderBy(l => l.Value.Order).Select(l => l.Key), converted.Select(r => teams.Single(t => t.Id == r.TeamId).Name));
        foreach (var registration in converted)
        {
            var team = teams.Single(t => t.Id == registration.TeamId);
            var old = legacy[team.Name];
            Assert.Equal(
                (old.TournamentId, old.Status, old.SeedRank, old.ContactEmail, old.Notes, old.PublicNameConsent),
                (registration.TournamentId, registration.Status, registration.SeedRank, registration.ContactEmail, registration.Notes, registration.PublicNameConsent));
            Assert.Equal(old.Players, Slots(registration.Id));
            Assert.Equal(old.Players, members.Where(m => m.TeamId == team.Id).OrderBy(m => m.Position).Select(m => m.PlayerId));
            Assert.Equal((old.Players[0], DemoTeamNotes, "active"), (team.CaptainPlayerId!.Value, team.Notes, team.Status));
        }
    }

    [Fact]
    public async Task Run_WithTheMultisportAndTeamsPacks_OnAFreshOrganization_LeavesTheTeamsPackNothingToDo()
    {
        var db = await MigratedWithAdminAsync();
        await AddTournamentAsync(db);

        var result = await RunAsync(Configuration(db, Slug, "multisport, teams"));

        Assert.Equal(
            (0, Lines(Migrated, AdminExists, PadelSeeded, MultisportSeeded, FutbolDrawn("multisport"), TeamsAlreadyConverted), ""),
            result);
    }

    [Fact]
    public async Task Run_WithTheTeamsPack_AndNoMultisportTournaments_WritesNothing()
    {
        var db = await MigratedWithAdminAsync();
        await AddTournamentAsync(db);

        var result = await RunAsync(Configuration(db, Slug, "teams"));

        Assert.Equal(
            (0, Lines(Migrated, AdminExists, PadelSeeded,
                "Demo data pack 'teams': the organization has no team tournament of the 'multisport' pack; nothing changed."), ""),
            result);
        await AssertOnlyThePadelTournamentAsync(db);
        await using var context = PostgreSqlFixture.CreateContext(db);
        Assert.False(await context.Teams.AnyAsync());
    }

    [Fact]
    public async Task Run_WithTheTeamsPack_ReportsEachRegistrationItCannotConvert_WithoutFailingTheMigration()
    {
        var db = await LegacyMultisportAsync("Los Halcones");
        var legacy = await LegacyRegistrationsAsync(db);
        await using (var context = PostgreSqlFixture.CreateContext(db))
        {
            // A real team already has the name; a registration names no team; a member can no longer be registered; the
            // organizer set rugby limits its 7-player teams do not meet.
            await context.Teams.Where(t => t.Name == "Los Halcones").ExecuteUpdateAsync(t => t.SetProperty(x => x.Notes, "Equipo real"));
            await context.TournamentRegistrations.Where(r => r.Id == legacy["Real Potrero"].Id)
                .ExecuteUpdateAsync(r => r.SetProperty(x => x.Notes, "Demo: inscripción de ejemplo"));
            var inactive = legacy["Unidos FC"].Players[1];
            await context.Players.Where(p => p.Id == inactive).ExecuteUpdateAsync(p => p.SetProperty(x => x.IsActive, false));
            await context.Tournaments.Where(t => t.Key == "demo-multisport-rugby")
                .ExecuteUpdateAsync(t => t.SetProperty(x => x.TeamMinMembers, (int?)8).SetProperty(x => x.TeamMaxMembers, (int?)12));
        }

        var first = await RunAsync(Configuration(db, Slug, "teams"));
        var second = await RunAsync(Configuration(db, Slug, "teams"));

        var rugbyErrors = legacy.Values.Where(l => l.Players.Count == 7).OrderBy(l => l.Order).Select(l =>
            $"Demo data pack 'teams': the {l.Status} registration {l.Id} was left as it is: its 7 player(s) are outside the member limits.");
        string[] futbolErrors =
        [
            "Demo data pack 'teams': the team 'Los Halcones' was refused (teams.name_taken); its registration was left as it is.",
            $"Demo data pack 'teams': the confirmed registration {legacy["Real Potrero"].Id} was left as it is: its notes name no team.",
            "Demo data pack 'teams': the team 'Unidos FC' was not registered (registrations.player_not_found); its former registration is cancelled.",
        ];
        Assert.Equal(
            (0, Lines(Migrated, AdminExists, PadelAlreadySeeded,
                "Demo data pack 'teams': " +
                "Demo Fútbol 5 Libre: member limits set to 5 to 10, 3 registration(s) converted to teams: 1 confirmed (1 seeded), 1 pending, 1 waitlisted; 3 not converted; " +
                "Demo Rugby Seven: member limits kept at 8 to 12, 0 registration(s) converted to teams: 0 confirmed (0 seeded), 0 pending, 0 waitlisted; 4 not converted.",
                FutbolDrawWaits("teams", 1, 2)),
                Lines([.. futbolErrors, .. rugbyErrors])),
            first);
        // A later run meets the same refusals for what is left and converts nothing again.
        Assert.Equal(
            (0, Lines(Migrated, AdminExists, PadelAlreadySeeded, TeamsAlreadyConverted, FutbolDrawWaits("teams", 1, 2)),
                Lines([futbolErrors[0], futbolErrors[1], .. rugbyErrors])),
            second);

        await using var check = PostgreSqlFixture.CreateContext(db);
        var ids = legacy.Values.Select(l => l.Id).ToList();
        var statuses = await check.TournamentRegistrations.AsNoTracking().Where(r => ids.Contains(r.Id)).ToDictionaryAsync(r => r.Id, r => r.Status);
        Assert.All(new[] { "Los Halcones", "Real Potrero", "Los Toros", "Club Scrum", "Pumitas del Sur", "Los Tackles" },
            name => Assert.Equal(legacy[name].Status, statuses[legacy[name].Id]));
        Assert.All(new[] { "Atlético Barrio", "Deportivo Esquina", "La Pelota Cansada", "Unidos FC" },
            name => Assert.Equal("cancelled", statuses[legacy[name].Id]));
        var registered = await check.TournamentRegistrations.AsNoTracking().Where(r => r.TeamId != null)
            .Join(check.Teams, r => r.TeamId, t => t.Id, (r, t) => new { t.Name, r.Status, r.SeedRank })
            .ToListAsync();
        Assert.Equal(
            [("Atlético Barrio", "confirmed", legacy["Atlético Barrio"].SeedRank), ("Deportivo Esquina", "pending", null), ("La Pelota Cansada", "waitlisted", null)],
            registered.OrderBy(r => r.Name, StringComparer.Ordinal).Select(r => (r.Name, r.Status, r.SeedRank)));
    }

    /// <summary>A registration of the old multisport pack, by team name, as the teams pack finds it.</summary>
    /// <param name="Order">Its position in registration order across both tournaments.</param>
    private sealed record LegacyRegistration(
        Guid Id,
        Guid TournamentId,
        string Status,
        int? SeedRank,
        string? ContactEmail,
        string? Notes,
        bool PublicNameConsent,
        IReadOnlyList<Guid> Players,
        int Order);

    /// <summary>
    /// What production has: the multisport pack as it ran before the API had teams. Its futbol and rugby registrations
    /// carry their players and the team name in the notes, without a team, the tournaments have no member limits and the
    /// futbol one has no draw. The teams named in <paramref name="keptTeams"/> stay, as a run of the teams pack that
    /// stopped halfway leaves them.
    /// </summary>
    private async Task<string> LegacyMultisportAsync(params string[] keptTeams)
    {
        var db = await MigratedWithAdminAsync();
        await AddTournamentAsync(db);
        Assert.Equal(0, (await RunAsync(Configuration(db, Slug, "multisport"))).ExitCode);

        await using var context = PostgreSqlFixture.CreateContext(db);
        await DeleteDrawsAsync(context);
        await context.TournamentRegistrations.Where(r => r.TeamId != null).ExecuteUpdateAsync(r => r.SetProperty(x => x.TeamId, (Guid?)null));
        var removed = context.Teams.Where(t => !keptTeams.Contains(t.Name)).Select(t => t.Id);
        await context.TeamMembers.Where(m => removed.Contains(m.TeamId)).ExecuteDeleteAsync();
        await context.Teams.Where(t => !keptTeams.Contains(t.Name)).ExecuteDeleteAsync();
        await context.Tournaments.Where(t => t.ModalityId == Teams).ExecuteUpdateAsync(t => t
            .SetProperty(x => x.TeamMinMembers, (int?)null)
            .SetProperty(x => x.TeamMaxMembers, (int?)null));
        return db;
    }

    /// <summary>The registrations of the teams tournaments, by the team name in their notes.</summary>
    private static async Task<Dictionary<string, LegacyRegistration>> LegacyRegistrationsAsync(string db)
    {
        await using var context = PostgreSqlFixture.CreateContext(db);
        var tournamentIds = await context.Tournaments.Where(t => t.ModalityId == Teams).Select(t => t.Id).ToListAsync();
        var rows = await context.TournamentRegistrations.AsNoTracking()
            .Where(r => tournamentIds.Contains(r.TournamentId))
            .OrderBy(r => r.CreatedAtUtc)
            .ToListAsync();
        var participants = await context.TournamentRegistrationParticipants.AsNoTracking().ToListAsync();
        return rows.Select((r, index) => new LegacyRegistration(
                r.Id, r.TournamentId, r.Status, r.SeedRank, r.ContactEmail, r.Notes, r.PublicNameConsent,
                participants.Where(p => p.RegistrationId == r.Id).OrderBy(p => p.SlotNumber).Select(p => p.PlayerId).ToList(),
                index))
            .ToDictionary(r => r.Notes!["Demo: equipo ".Length..]);
    }

    private static async Task DeleteDrawsAsync(ZonarHubDbContext context)
    {
        await context.TournamentDrawMatchResults.ExecuteDeleteAsync();
        await context.TournamentDraws.ExecuteDeleteAsync();
    }

    /// <summary>The tournament's draw as the backoffice reads it, acting as the bootstrap administrator.</summary>
    private static async Task<TournamentDrawResponse> DrawAsync(string db, Guid tournamentId)
    {
        Guid adminId;
        await using (var context = PostgreSqlFixture.CreateContext(db))
            adminId = await context.Users.Where(u => u.Email == AdminEmail).Select(u => u.Id).SingleAsync();

        await using var services = DemoDataSeeder.BuildServices(Configuration(db, null, null), adminId);
        var draw = await DemoDataSeeder.SendAsync(services, new GetTournamentDrawQuery(tournamentId), CancellationToken.None);
        Assert.True(draw.IsSuccess);
        return draw.Value;
    }

    private Task<string> MigratedWithAdminAsync() => MigratedWithAdminAsync(_databases);

    /// <summary>A new database of <paramref name="databases"/>, migrated, with the bootstrap administrator.</summary>
    internal static async Task<string> MigratedWithAdminAsync(DemoDatabases databases)
    {
        var db = await databases.CreateEmptyAsync();
        await RunAsync(Configuration(db, null, null));
        return db;
    }

    /// <summary>A public men's doubles padel tournament of the 7ª category, like the owner's current one.</summary>
    internal static async Task<TournamentRow> AddTournamentAsync(string db)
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

    internal static string Lines(params string[] lines) => string.Join(Environment.NewLine, lines);

    internal static IConfiguration Configuration(string connectionString, string? slug, string? packs, bool withAdmin = true) =>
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

    internal static async Task<(int ExitCode, string Output, string Error)> RunAsync(IConfiguration configuration)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = await DatabaseMigrationCommand.RunAsync(configuration, output, error, CancellationToken.None);

        return (exitCode, output.ToString().TrimEnd(), error.ToString().TrimEnd());
    }
}
