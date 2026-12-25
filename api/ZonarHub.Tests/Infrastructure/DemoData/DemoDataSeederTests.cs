using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using ZonarHub.Infrastructure.Persistence.Relational;
using ZonarHub.Infrastructure.Persistence.Relational.Rows;
using ZonarHub.Tests.Infrastructure.Persistence.Relational;

namespace ZonarHub.Tests.Infrastructure.DemoData;

/// <summary>The demo data step of <c>--migrate</c> (<c>DemoData:TournamentSlug</c>) against a real PostgreSQL database.</summary>
[Collection(PostgreSqlCollection.Name)]
public sealed class DemoDataSeederTests(PostgreSqlFixture fixture) : IAsyncLifetime
{
    private const string Slug = "torneo-demo-2026";
    private const string AdminEmail = "admin@bootstrap.test";
    private const string AdminPassword = "S3cret-Bootstrap-Pw";

    private static readonly Guid Male = Guid.Parse("a1000000-0000-0000-0000-000000000001");
    private static readonly Guid Female = Guid.Parse("a1000000-0000-0000-0000-000000000002");
    private static readonly Guid Mixed = Guid.Parse("a1000000-0000-0000-0000-000000000003");
    private static readonly Guid Unspecified = Guid.Parse("a1000000-0000-0000-0000-000000000004");
    private static readonly Guid Sixth = Guid.Parse("b1000000-0000-0000-0000-000000000006");
    private static readonly Guid Seventh = Guid.Parse("b1000000-0000-0000-0000-000000000007");
    private static readonly Guid Doubles = Guid.Parse("550e8400-e29b-41d4-a716-446655440002");

    private const string Migrated = "Database migration completed with PostgreSql: 0 migration(s) applied.";
    private const string AdminExists = "System admin bootstrap: the user from Bootstrap:SystemAdmin:Email already exists; nothing changed.";
    private const string AlreadySeeded =
        "Demo data: the organization of the tournament from DemoData:TournamentSlug already has demo players; nothing changed.";

    private readonly DemoDatabases _databases = new(fixture);

    public Task InitializeAsync() => Task.CompletedTask;

    public Task DisposeAsync() => _databases.ClearPoolsAsync();

    [Fact]
    public async Task Run_SeedsTheTournamentOnce_ThroughTheAdminRules()
    {
        var db = await MigratedWithAdminAsync();
        var tournament = await AddTournamentAsync(db, maxPairs: 16);

        var first = await RunAsync(Configuration(db, Slug));
        var second = await RunAsync(Configuration(db, Slug));

        Assert.Equal(
            (0, Lines(Migrated, AdminExists,
                "Demo data: seeded the tournament from DemoData:TournamentSlug with 28 player(s) and 13 registration(s): " +
                "6 confirmed (4 seeded), 4 pending, 2 waitlisted, 1 cancelled; 1 for gender review."), ""),
            first);
        Assert.Equal((0, Lines(Migrated, AdminExists, AlreadySeeded), ""), second);

        await using var context = PostgreSqlFixture.CreateContext(db);
        var players = await context.Players.AsNoTracking().OrderBy(p => p.DocumentId).ToListAsync();
        Assert.Equal(28, players.Count);
        Assert.All(players, p =>
        {
            Assert.Equal(tournament.OrganizationId, p.OrganizationId);
            Assert.EndsWith(" (Demo)", p.LastName, StringComparison.Ordinal);
            Assert.Matches(@"^\+54 9 11 5555-\d{4}$", p.Phone!);
            Assert.Matches(@"^9\d{7}$", p.DocumentId!);
            Assert.True(p.IsActive);
            Assert.NotNull(p.BirthDate);
            Assert.NotNull(p.Club);
        });
        Assert.Equal(Enumerable.Range(1, 28).Select(n => $"demo+{n}@zonarhub.test"), players.Select(p => p.Email));
        Assert.Equal(27, players.Count(p => p.GenderId == Male));
        Assert.Equal(1, players.Count(p => p.GenderId == Unspecified));
        // Registered players take the tournament's category; the two spares a neighbouring one (6ª, and 7ª because the
        // level above, Promocional, is inactive).
        Assert.Equal(27, players.Count(p => p.CategoryId == Seventh));
        Assert.Equal(1, players.Count(p => p.CategoryId == Sixth));

        var registrations = await context.TournamentRegistrations.AsNoTracking().ToListAsync();
        Assert.Equal(13, registrations.Count);
        Assert.All(registrations, r =>
        {
            Assert.Equal(("admin", "pending", "Demo: inscripción de ejemplo"), (r.Source, r.PaymentStatus, r.Notes));
            Assert.Equal(tournament.OrganizationId, r.OrganizationId);
        });
        Assert.Equal(
            new Dictionary<string, int> { ["cancelled"] = 1, ["confirmed"] = 6, ["pending"] = 4, ["waitlisted"] = 2 },
            registrations.GroupBy(r => r.Status).OrderBy(g => g.Key).ToDictionary(g => g.Key, g => g.Count()));
        Assert.Equal([1, 2, 3, 4], registrations.Where(r => r.SeedRank is not null).Select(r => r.SeedRank!.Value).Order());
        Assert.All(registrations.Where(r => r.SeedRank is not null), r => Assert.Equal("confirmed", r.Status));
        var review = Assert.Single(registrations, r => r.RequiresGenderReview);
        Assert.Equal("pending", review.Status);
        Assert.Equal(1, registrations.Single(r => r.Status == "cancelled").Revision);

        var participants = await context.TournamentRegistrationParticipants.AsNoTracking().ToListAsync();
        Assert.Equal(26, participants.Count);
        Assert.Equal(26, participants.Select(p => p.PlayerId).Distinct().Count());
        Assert.Contains(participants, p => p.RegistrationId == review.Id && p.PlayerId == players.Single(x => x.GenderId == Unspecified).Id);
    }

    [Fact]
    public async Task Run_WhenThePlacesRunOut_LetsTheStoreWaitlist_AndRequestsTheRestPending()
    {
        var db = await MigratedWithAdminAsync();
        await AddTournamentAsync(db, maxPairs: 4);

        var (exitCode, output, error) = await RunAsync(Configuration(db, Slug));

        Assert.Equal((0, ""), (exitCode, error));
        Assert.EndsWith(
            "with 28 player(s) and 13 registration(s): 4 confirmed (4 seeded), 0 pending, 8 waitlisted, 1 cancelled; 1 for gender review.",
            output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Run_ForAMixedTournamentWithoutCategory_PairsAManAndAWoman_WithRotatingCategories()
    {
        var db = await MigratedWithAdminAsync();
        await AddTournamentAsync(db, maxPairs: null, Mixed, categoryId: null, modalityId: null);

        var (exitCode, output, error) = await RunAsync(Configuration(db, Slug));

        Assert.Equal((0, ""), (exitCode, error));
        // A mixed slot admits any gender, so the unspecified player needs no review.
        Assert.EndsWith(
            "with 28 player(s) and 13 registration(s): 6 confirmed (4 seeded), 4 pending, 2 waitlisted, 1 cancelled; 0 for gender review.",
            output, StringComparison.Ordinal);
        await using var context = PostgreSqlFixture.CreateContext(db);
        var players = await context.Players.AsNoTracking().ToDictionaryAsync(p => p.Id);
        var pairs = (await context.TournamentRegistrationParticipants.AsNoTracking().ToListAsync())
            .GroupBy(p => p.RegistrationId)
            .Select(g => g.OrderBy(p => p.SlotNumber).Select(p => players[p.PlayerId].GenderId).ToList())
            .ToList();
        Assert.Equal(12, pairs.Count(pair => pair.SequenceEqual([Male, Female])));
        Assert.Single(pairs, pair => pair.SequenceEqual([Unspecified, Female]));
        Assert.True(players.Values.Select(p => p.CategoryId).Distinct().Count() > 1);
    }

    [Fact]
    public async Task Run_WhenTheRulesRefuseTheRegistrations_ReportsEachCode_AndKeepsThePlayers()
    {
        var db = await MigratedWithAdminAsync();
        var tournament = await AddTournamentAsync(db, maxPairs: null);
        await using (var context = PostgreSqlFixture.CreateContext(db))
        {
            var profile = new EligibilityProfileRow
            {
                Id = Guid.NewGuid(),
                OrganizationId = tournament.OrganizationId,
                Name = "Senior",
                NameNormalized = "senior",
                IsActive = true,
                CreatedAtUtc = DateTime.UtcNow,
                UpdatedAtUtc = DateTime.UtcNow,
            };
            context.EligibilityProfiles.Add(profile);
            context.EligibilityProfileSlots.AddRange(
                new EligibilityProfileSlotRow { ProfileId = profile.Id, SlotNumber = 1, MinAge = 70, Required = true },
                new EligibilityProfileSlotRow { ProfileId = profile.Id, SlotNumber = 2, MinAge = 70, Required = true });
            var row = await context.Tournaments.SingleAsync(t => t.Id == tournament.Id);
            row.EligibilityProfileId = profile.Id;
            await context.SaveChangesAsync();
        }

        var (exitCode, output, error) = await RunAsync(Configuration(db, Slug));

        Assert.Equal(0, exitCode);
        Assert.EndsWith(
            "with 28 player(s) and 0 registration(s): 0 confirmed (0 seeded), 0 pending, 0 waitlisted, 0 cancelled; " +
            "0 for gender review; 13 refused.",
            output, StringComparison.Ordinal);
        var refusals = error.Split(Environment.NewLine);
        Assert.Equal(13, refusals.Length);
        Assert.Equal("Demo data: a confirmed registration was refused (registrations.age_out_of_range).", refusals[0]);
        Assert.Equal("Demo data: a cancelled registration was refused (registrations.age_out_of_range).", refusals[11]);
    }

    [Fact]
    public async Task Run_WhenTheSeedRanksAreTaken_LeavesThemAsTheyAre_AndSaysSo()
    {
        var db = await MigratedWithAdminAsync();
        var tournament = await AddTournamentAsync(db, maxPairs: null);
        var existing = await AddPlayerAsync(db, tournament.OrganizationId, "90000999", "real@player.test");
        await using (var context = PostgreSqlFixture.CreateContext(db))
        {
            var registration = new TournamentRegistrationRow
            {
                Id = Guid.NewGuid(),
                TournamentId = tournament.Id,
                OrganizationId = tournament.OrganizationId,
                Status = "confirmed",
                Source = "admin",
                PaymentStatus = "pending",
                SeedRank = 1,
                IsActive = true,
                CreatedAtUtc = DateTime.UtcNow,
                UpdatedAtUtc = DateTime.UtcNow,
            };
            context.TournamentRegistrations.Add(registration);
            context.TournamentRegistrationParticipants.Add(new TournamentRegistrationParticipantRow
            {
                RegistrationId = registration.Id,
                SlotNumber = 1,
                TournamentId = tournament.Id,
                ActiveTournamentId = tournament.Id,
                PlayerId = existing,
            });
            await context.SaveChangesAsync();
        }

        var (exitCode, output, error) = await RunAsync(Configuration(db, Slug));

        Assert.Equal((0, "Demo data: the seed ranks were not set (registrations.seed_duplicate)."), (exitCode, error));
        Assert.EndsWith("13 registration(s): 6 confirmed (0 seeded), 4 pending, 2 waitlisted, 1 cancelled; 1 for gender review.",
            output, StringComparison.Ordinal);
        await using var check = PostgreSqlFixture.CreateContext(db);
        Assert.Equal([1], await check.TournamentRegistrations.Where(r => r.SeedRank != null).Select(r => r.SeedRank!.Value).ToListAsync());
    }

    [Fact]
    public async Task Run_WithAnUnknownSlug_SkipsAndNamesTheSetting()
    {
        var db = await MigratedWithAdminAsync();
        await AddTournamentAsync(db, maxPairs: 16);

        var result = await RunAsync(Configuration(db, "  otro-torneo "));

        Assert.Equal(
            (0, Lines(Migrated, AdminExists),
                "Demo data skipped: no tournament has the public slug 'otro-torneo' from DemoData:TournamentSlug."),
            result);
        await AssertNothingSeededAsync(db);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    public async Task Run_WithoutTheSetting_DoesNothing(string? slug)
    {
        var db = await MigratedWithAdminAsync();
        await AddTournamentAsync(db, maxPairs: 16);

        var result = await RunAsync(Configuration(db, slug));

        Assert.Equal((0, Lines(Migrated, AdminExists), ""), result);
        await AssertNothingSeededAsync(db);
    }

    [Fact]
    public async Task Run_WithoutASystemAdministrator_SkipsWithoutFailing()
    {
        var db = await _databases.CreateEmptyAsync();
        await RunAsync(Configuration(db, null, withAdmin: false));
        await AddTournamentAsync(db, maxPairs: 16);

        var result = await RunAsync(Configuration(db, Slug, withAdmin: false));

        Assert.Equal(
            (0, Migrated,
                "Demo data skipped: no active system administrator exists to act as; set Bootstrap:SystemAdmin:Email so the bootstrap creates one."),
            result);
        await AssertNothingSeededAsync(db);
    }

    [Fact]
    public async Task Run_WhenAPlayerIsRefused_ReportsTheFailure_WithoutFailingTheMigration()
    {
        var db = await MigratedWithAdminAsync();
        var tournament = await AddTournamentAsync(db, maxPairs: 16);
        await AddPlayerAsync(db, tournament.OrganizationId, "90000001", "real@player.test");

        var result = await RunAsync(Configuration(db, Slug));

        Assert.Equal(
            (0, Lines(Migrated, AdminExists),
                "Demo data from DemoData:TournamentSlug failed: the player demo+1@zonarhub.test was refused (players.document_taken)."),
            result);
        await using var context = PostgreSqlFixture.CreateContext(db);
        Assert.Equal(1, await context.Players.CountAsync());
    }

    private async Task<string> MigratedWithAdminAsync()
    {
        var db = await _databases.CreateEmptyAsync();
        await RunAsync(Configuration(db, null));
        return db;
    }

    /// <summary>A public men's doubles tournament of the 7ª category, like the owner's current one.</summary>
    private static Task<TournamentRow> AddTournamentAsync(string db, int? maxPairs) =>
        AddTournamentAsync(db, maxPairs, Male, Seventh, Doubles);

    private static async Task<TournamentRow> AddTournamentAsync(
        string db,
        int? maxPairs,
        Guid? genderId,
        Guid? categoryId,
        Guid? modalityId)
    {
        await using var context = PostgreSqlFixture.CreateContext(db);
        var tenant = TestRows.Tenant("demo");
        var organization = TestRows.Organization();
        organization.TenantId = tenant.Id;
        var tournament = TestRows.Tournament(organization.Id, []);
        tournament.PublicSlug = Slug;
        tournament.IsPublic = true;
        tournament.MaxPairs = maxPairs;
        tournament.GenderId = genderId;
        tournament.CategoryId = categoryId;
        tournament.ModalityId = modalityId;
        context.AddRange(tenant, organization, tournament);
        await context.SaveChangesAsync();
        return tournament;
    }

    private static async Task<Guid> AddPlayerAsync(string db, Guid organizationId, string document, string email)
    {
        await using var context = PostgreSqlFixture.CreateContext(db);
        var player = new PlayerRow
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
        };
        context.Players.Add(player);
        await context.SaveChangesAsync();
        return player.Id;
    }

    private static async Task AssertNothingSeededAsync(string db)
    {
        await using var context = PostgreSqlFixture.CreateContext(db);
        Assert.False(await context.Players.AnyAsync());
        Assert.False(await context.TournamentRegistrations.AnyAsync());
    }

    private static string Lines(params string[] lines) => string.Join(Environment.NewLine, lines);

    private static IConfiguration Configuration(string connectionString, string? slug, bool withAdmin = true) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Persistence:Provider"] = "PostgreSql",
                ["ConnectionStrings:ZonarHub"] = connectionString,
                ["Bootstrap:SystemAdmin:Email"] = withAdmin ? AdminEmail : null,
                ["Bootstrap:SystemAdmin:Password"] = withAdmin ? AdminPassword : null,
                ["DemoData:TournamentSlug"] = slug,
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
