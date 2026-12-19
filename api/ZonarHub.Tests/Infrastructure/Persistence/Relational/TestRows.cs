using System.Text.Json;
using ZonarHub.Infrastructure.Persistence.Relational.Rows;

namespace ZonarHub.Tests.Infrastructure.Persistence.Relational;

/// <summary>
/// Minimal valid rows for relational tests; every value the API would set is set.
/// </summary>
internal static class TestRows
{
    internal static readonly Guid PadelSportId = Guid.Parse("1c65fdf8-76fc-4a91-a2b5-1d70791bfde1");

    private static readonly DateTime Now = new(2026, 12, 19, 12, 0, 0, DateTimeKind.Utc);

    internal static TenantRow Tenant(string key) => new()
    {
        Id = Guid.NewGuid(),
        Name = $"Tenant {key}",
        Key = key,
        ContactEmail = $"{key}@example.test",
        PlanType = "starter",
        IsActive = true,
        CreatedAtUtc = Now,
        UpdatedAtUtc = Now,
    };

    internal static OrganizationRow Organization() => new()
    {
        Id = Guid.NewGuid(),
        TenantId = Guid.NewGuid(),
        DisplayName = "Circuit",
        Type = "circuito",
        IsActive = true,
        CreatedByUserId = Guid.NewGuid(),
        CreatedAtUtc = Now,
        UpdatedAtUtc = Now,
    };

    internal static CourtRow Court(Guid complexId) => new()
    {
        Id = Guid.NewGuid(),
        ComplexId = complexId,
        Name = "Court 1",
        IsActive = true,
        CreatedAtUtc = Now,
    };

    internal static TournamentRow Tournament(Guid organizationId, List<Guid> selectedCourtIds) => new()
    {
        Id = Guid.NewGuid(),
        OrganizationId = organizationId,
        SportId = PadelSportId,
        Name = "Open",
        StartDate = new DateOnly(2027, 1, 10),
        EndDate = new DateOnly(2027, 1, 12),
        IsActive = true,
        SelectedCourtIds = selectedCourtIds,
        RegistrationFeePerPair = 1234.56m,
        CreatedAtUtc = Now,
        UpdatedAtUtc = Now,
    };

    internal static TournamentDrawRow Draw(Guid tournamentId, Guid organizationId, string optionsJson) => new()
    {
        Id = Guid.NewGuid(),
        TournamentId = tournamentId,
        OrganizationId = organizationId,
        Status = "draft",
        Format = "singleElimination",
        ParticipationFormat = "pair",
        RandomizationMode = "seeded",
        Seed = "42",
        Options = Json(optionsJson),
        Request = Json("""{"version":1}"""),
        Structure = Json("""{"version":1,"phases":[]}"""),
        CreatedAtUtc = Now,
        UpdatedAtUtc = Now,
    };

    internal static JsonElement Json(string text)
    {
        using var document = JsonDocument.Parse(text);
        return document.RootElement.Clone();
    }
}
