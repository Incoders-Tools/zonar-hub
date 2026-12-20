using ZonarHub.Application.Abstractions;
using ZonarHub.Infrastructure.Persistence.Relational;
using ZonarHub.Infrastructure.Persistence.Relational.PostgreSql;
using ZonarHub.Infrastructure.Persistence.Relational.Rows;

namespace ZonarHub.Tests.Infrastructure.Persistence.Relational.Repositories.VenueAndTournament;

/// <summary>
/// Rows and helpers shared by the venue and tournament repository tests. Every test creates its own organization,
/// so tests of one class never read each other's rows from the class database.
/// </summary>
internal static class VenueData
{
    internal static readonly Guid PadelSportId = TestRows.PadelSportId;
    internal static readonly Guid TenisSportId = Guid.Parse("f57e77a7-24ba-4fd3-a0d3-0b89df6222d2");

    internal static readonly DateTime Earlier = new(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc);
    internal static readonly DateTime Now = new(2026, 12, 19, 12, 0, 0, DateTimeKind.Utc);

    internal static ComplexRow Complex(Guid organizationId, string name = "Venue", string? key = null) => new()
    {
        Id = Guid.NewGuid(),
        OrganizationId = organizationId,
        Name = name,
        Address = "Street 1",
        Key = key,
        IsActive = true,
        CreatedAtUtc = Earlier,
        UpdatedAtUtc = Earlier,
    };

    internal static CourtRow Court(Guid complexId, string name = "Court") => new()
    {
        Id = Guid.NewGuid(),
        ComplexId = complexId,
        Name = name,
        IsActive = true,
        CreatedAtUtc = Earlier,
    };

    /// <summary>Stores the rows in one save; EF orders the inserts by their foreign keys.</summary>
    internal static async Task StoreAsync(string connectionString, params object[] rows)
    {
        await using var context = PostgreSqlFixture.CreateContext(connectionString);
        context.AddRange(rows);
        await context.SaveChangesAsync();
    }

    /// <summary>A fresh organization, stored.</summary>
    internal static async Task<OrganizationRow> OrganizationAsync(string connectionString)
    {
        var organization = TestRows.Organization();
        await StoreAsync(connectionString, organization);
        return organization;
    }

    internal static ZonarHubDbContext Context(string connectionString) => PostgreSqlFixture.CreateContext(connectionString);

    /// <summary>The classifier the PostgreSQL provider registers.</summary>
    internal static IDatabaseErrorClassifier Classifier { get; } = new PostgreSqlProvider().ErrorClassifier;

    internal sealed class FixedClock(DateTime utcNow) : IClock
    {
        public DateTime UtcNow => utcNow;
    }
}
