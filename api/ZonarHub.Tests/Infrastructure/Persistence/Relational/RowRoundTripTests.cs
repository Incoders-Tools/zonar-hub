using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using ZonarHub.Infrastructure.Persistence.Relational;
using ZonarHub.Infrastructure.Persistence.Relational.Rows;

namespace ZonarHub.Tests.Infrastructure.Persistence.Relational;

/// <summary>
/// Every table stores a fully populated row and returns every column unchanged, honoring the foreign keys
/// between them.
/// </summary>
[Collection(PostgreSqlCollection.Name)]
public sealed class RowRoundTripTests(PostgreSqlFixture fixture)
{
    private static readonly DateTime Created = new(2026, 12, 1, 9, 30, 15, DateTimeKind.Utc);
    private static readonly DateTime Updated = new(2026, 12, 2, 18, 45, 30, DateTimeKind.Utc);
    private static readonly Guid Gender = Guid.Parse("a1000000-0000-0000-0000-000000000002");
    private static readonly Guid Category = Guid.Parse("b1000000-0000-0000-0000-000000000003");

    [Fact]
    public async Task EveryTable_ReturnsEveryColumnAsWritten()
    {
        var graph = BuildGraph();
        var connectionString = await fixture.DatabaseForAsync(GetType());
        await using (var writer = PostgreSqlFixture.CreateContext(connectionString))
        {
            writer.AddRange(graph);
            await writer.SaveChangesAsync();
        }

        await using var reader = PostgreSqlFixture.CreateContext(connectionString);
        AssertSame(graph, await reader.Tenants.ToListAsync());
        AssertSame(graph, await reader.Organizations.ToListAsync());
        AssertSame(graph, await reader.Users.ToListAsync());
        AssertSame(graph, await reader.OrganizationSports.ToListAsync());
        AssertSame(graph, await reader.TenantSports.ToListAsync());
        AssertSame(graph, await reader.UserOrganizationAssignments.ToListAsync());
        AssertSame(graph, await reader.UserOrganizationPermissions.ToListAsync());
        AssertSame(graph, await reader.SystemSettings.ToListAsync());
        AssertSame(graph, await reader.Complexes.ToListAsync());
        AssertSame(graph, await reader.Courts.ToListAsync());
        AssertSame(graph, await reader.CourtSports.ToListAsync());
        AssertSame(graph, await reader.EligibilityProfiles.ToListAsync());
        AssertSame(graph, await reader.EligibilityProfileSlots.ToListAsync());
        AssertSame(graph, await reader.Tournaments.ToListAsync());
        AssertSame(graph, await reader.Players.ToListAsync());
        AssertSame(graph, await reader.TournamentRegistrations.ToListAsync());
        AssertSame(graph, await reader.TournamentRegistrationParticipants.ToListAsync());
        AssertSame(graph, await reader.TournamentDraws.ToListAsync());
        AssertSame(graph, await reader.TournamentDrawMatchResults.ToListAsync());
        AssertSame(graph, await reader.ImpersonationSessions.ToListAsync());
        AssertSame(graph, await reader.ImpersonationAudit.ToListAsync());
    }

    private static List<object> BuildGraph()
    {
        var tenant = new TenantRow
        {
            Id = Guid.NewGuid(), Name = "Tenant", Key = "tenant-round-trip", ContactEmail = "owner@example.test",
            PlanType = "pro", IsActive = false, CreatedAtUtc = Created, UpdatedAtUtc = Updated,
        };
        var organization = new OrganizationRow
        {
            Id = Guid.NewGuid(), TenantId = tenant.Id, DisplayName = "Circuit", LegalName = "Circuit SA",
            Description = "Description", Type = "academia", LogoUrl = "https://cdn.example.test/logo.png", IsActive = true,
            CreatedByUserId = Guid.NewGuid(), CreatedAtUtc = Created, UpdatedAtUtc = Updated, PublicProfileEnabled = true,
            WebsiteUrl = "https://example.test", InstagramUrl = "https://instagram.example.test",
            FacebookUrl = "https://facebook.example.test", TiktokUrl = "https://tiktok.example.test",
            YoutubeUrl = "https://youtube.example.test", WhatsappPhone = "+5491100000000", ContactEmail = "hello@example.test",
        };
        var user = new UserRow
        {
            Id = Guid.NewGuid(), Email = "admin@example.test", FullName = "Ada Admin", Phone = "+5491111111111",
            BirthDate = new DateOnly(1990, 5, 17), PasswordHash = "hash", Role = "admin", RoleId = "role002",
            TenantId = tenant.Id, OrganizationId = organization.Id, AvatarUrl = "https://cdn.example.test/a.png",
            Locale = "es", DateFormat = "dd/MM/yyyy", IsEmailVerified = true, IsActive = true, CreatedAtUtc = Created,
            UpdatedAtUtc = Updated, VerificationCode = "123456", VerificationCodeExpiresAtUtc = Updated,
            PasswordResetToken = "reset", PasswordResetTokenExpiresAtUtc = Updated, RefreshToken = "refresh",
            RefreshTokenExpiresAtUtc = Updated,
        };
        var complex = new ComplexRow
        {
            Id = Guid.NewGuid(), OrganizationId = organization.Id, Name = "Complex", Address = "Street 1",
            Location = "-34.6,-58.4", IsActive = true, CreatedAtUtc = Created, UpdatedAtUtc = Updated, Key = "complex",
            SortOrder = 2, Preponderance = 3, Description = "Indoor courts", LogoImagePath = "logo.png",
            CoverImagePath = "cover.png", LayoutDiagramPath = "layout.png",
        };
        var court = new CourtRow
        {
            Id = Guid.NewGuid(), ComplexId = complex.Id, Name = "Court 1", IsActive = true, CreatedAtUtc = Created,
            SurfaceType = "glass", IsIndoor = true,
        };
        var profile = new EligibilityProfileRow
        {
            Id = Guid.NewGuid(), OrganizationId = organization.Id, Name = "Mixed Pairs", NameNormalized = "mixed pairs",
            Description = "One of each", IsActive = true, CreatedAtUtc = Created, UpdatedAtUtc = Updated,
        };
        var tournament = new TournamentRow
        {
            Id = Guid.NewGuid(), OrganizationId = organization.Id, ComplexId = complex.Id, SportId = TestRows.PadelSportId,
            Name = "Open", StartDate = new DateOnly(2027, 1, 10), EndDate = new DateOnly(2027, 1, 12),
            Status = "registration_open", IsActive = true, CreatedAtUtc = Created, UpdatedAtUtc = Updated, Key = "open",
            CategoryId = Category, GenderId = Gender, ModalityId = Guid.Parse("550e8400-e29b-41d4-a716-446655440002"),
            TournamentTypeId = Guid.NewGuid(), RuleSetId = Guid.Parse("22222222-2222-2222-2222-000000000001"),
            RegistrationStartDate = new DateOnly(2026, 12, 20), RegistrationEndDate = new DateOnly(2027, 1, 5), MaxPairs = 16,
            Description = "Description", Rules = "Rules", ImageUrl = "image.png", CoverImageUrl = "cover.png",
            RegistrationFeePerPair = 1500.50m, PrizeMoney = 99999.99m, PointsToAward = 100, SumValue = 12.25m,
            Observations = "Notes", SelectedCourtIds = [court.Id], IsPublic = true, PublicSlug = "open-2027",
            EligibilityProfileId = profile.Id, RegistrationsClosed = true, RegistrationsClosedAtUtc = Updated,
        };
        var player = new PlayerRow
        {
            Id = Guid.NewGuid(), OrganizationId = organization.Id, UserId = user.Id, FirstName = "Ada", LastName = "Lovelace",
            Email = "ada@example.test", Phone = "+5491122222222", DocumentId = "30111222", BirthDate = new DateOnly(1995, 1, 2),
            GenderId = Gender, CategoryId = Category, Club = "Club", IsActive = true, CreatedAtUtc = Created, UpdatedAtUtc = Updated,
        };
        var registration = new TournamentRegistrationRow
        {
            Id = Guid.NewGuid(), TournamentId = tournament.Id, OrganizationId = organization.Id, Status = "confirmed",
            Source = "admin", PaymentStatus = "paid", ContactEmail = "ada@example.test", Notes = "Notes",
            PublicNameConsent = true, SeedRank = 2, RequiresGenderReview = true, IsActive = true, Revision = 3, CreatedAtUtc = Created, UpdatedAtUtc = Updated,
        };
        var draw = new TournamentDrawRow
        {
            Id = Guid.NewGuid(), TournamentId = tournament.Id, OrganizationId = organization.Id, Status = "published",
            Format = "roundRobin", ParticipationFormat = "pair", RandomizationMode = "random", Seed = "12345678901234567890",
            Options = TestRows.Json("""{"version":1}"""), Request = TestRows.Json("""{"version":1,"entries":[]}"""),
            Structure = TestRows.Json("""{"version":1,"phases":[{"rounds":[]}]}"""), PublishedAtUtc = Updated,
            CreatedAtUtc = Created, UpdatedAtUtc = Updated, Revision = 7,
        };
        var session = new ImpersonationSessionRow
        {
            Id = Guid.NewGuid(), RealUserId = user.Id, TargetUserId = Guid.NewGuid(), StartedAt = Created,
            ExpiresAt = Updated, RevokedAt = Updated, TenantId = tenant.Id, Reason = "Support ticket",
        };

        return
        [
            tenant, organization, user, complex, court, profile, tournament, player, registration, draw, session,
            new OrganizationSportRow { OrganizationId = organization.Id, SportId = TestRows.PadelSportId, CreatedAtUtc = Created },
            new TenantSportRow { TenantId = tenant.Id, SportId = TestRows.PadelSportId, CreatedAtUtc = Created },
            new UserOrganizationAssignmentRow { UserId = user.Id, OrganizationId = organization.Id, SortOrder = 1, CreatedAtUtc = Created },
            new UserOrganizationPermissionRow
            {
                UserId = user.Id, OrganizationId = organization.Id, ToolKey = "dashboard", CreatedAtUtc = Created, UpdatedAtUtc = Updated,
            },
            new SystemSettingRow
            {
                Id = Guid.NewGuid(), Key = "UI.Theme", Value = "\"dark\"", Scope = "user", TenantId = tenant.Id, UserId = user.Id,
                OwnerScopeKey = $"ui.theme|user|{tenant.Id}|{user.Id}", CreatedAtUtc = Created, UpdatedAtUtc = Updated,
            },
            new CourtSportRow { CourtId = court.Id, SportId = TestRows.PadelSportId },
            new EligibilityProfileSlotRow
            {
                ProfileId = profile.Id, SlotNumber = 1, GenderId = Gender, CategoryId = Category, MinAge = 18, MaxAge = 45,
                Label = "Player 1", Required = false,
            },
            new TournamentRegistrationParticipantRow
            {
                RegistrationId = registration.Id, SlotNumber = 1, TournamentId = tournament.Id,
                ActiveTournamentId = tournament.Id, PlayerId = player.Id,
            },
            new TournamentDrawMatchResultRow
            {
                DrawId = draw.Id, MatchId = "r1-m1", Status = "completed", Sets = TestRows.Json("""[{"home":6,"away":4}]"""),
                WinnerSide = "home", CourtId = court.Id, CourtName = "Court 1", ScheduledAtUtc = Created,
                StartedAtUtc = Created, FinishedAtUtc = Updated, CreatedAtUtc = Created, UpdatedAtUtc = Updated,
            },
            new ImpersonationAuditRow
            {
                Id = Guid.NewGuid(), SessionId = session.Id, RealUserId = user.Id, EffectiveUserId = session.TargetUserId,
                Method = "GET", Path = "/api/tournaments", Status = 200, Ip = "203.0.113.7", UserAgent = "tests",
                OccurredAt = Updated, EventType = "request",
            },
        ];
    }

    private static void AssertSame<TRow>(List<object> graph, List<TRow> stored)
    {
        var expected = Assert.Single(graph.OfType<TRow>());
        var actual = Assert.Single(stored);

        Assert.All(typeof(TRow).GetProperties(), property =>
        {
            var (want, got) = (property.GetValue(expected), property.GetValue(actual));
            switch (want)
            {
                case JsonElement json:
                    Assert.Equal(json.GetRawText(), ((JsonElement)got!).GetRawText());
                    break;
                case List<Guid> ids:
                    Assert.Equal(ids, (List<Guid>)got!);
                    break;
                default:
                    Assert.True(Equals(want, got), $"{typeof(TRow).Name}.{property.Name}: expected {want}, got {got}");
                    break;
            }
        });
    }
}
