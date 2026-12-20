using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Npgsql;
using ZonarHub.Infrastructure.Persistence.Relational;
using ZonarHub.Infrastructure.Persistence.Relational.PostgreSql;
using ZonarHub.Infrastructure.Persistence.Relational.Rows;

namespace ZonarHub.Tests.Infrastructure.Persistence.Relational.Repositories.Registrations;

/// <summary>Rows and contexts shared by the registration repository tests; every test seeds its own organization.</summary>
internal static class RegistrationTestData
{
    internal static readonly Guid Female = Guid.Parse("a1000000-0000-0000-0000-000000000002");
    internal static readonly Guid Fourth = Guid.Parse("b1000000-0000-0000-0000-000000000003");
    internal static readonly DateTime Created = new(2026, 11, 1, 8, 0, 0, DateTimeKind.Utc);

    internal static ZonarHubDbContext Context(string connectionString, params IInterceptor[] interceptors)
    {
        var options = new DbContextOptionsBuilder<ZonarHubDbContext>();
        new PostgreSqlProvider().Configure(options, connectionString);
        if (interceptors.Length > 0)
            options.AddInterceptors(interceptors);

        return new ZonarHubDbContext(options.Options);
    }

    internal static async Task SeedAsync(string connectionString, params object[] rows)
    {
        await using var context = Context(connectionString);
        context.AddRange(rows);
        await context.SaveChangesAsync();
    }

    /// <summary>Runs one statement on its own connection (autocommit), outside every repository context.</summary>
    internal static async Task ExecuteAsync(string connectionString, string sql, params object[] parameters)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        foreach (var value in parameters)
            command.Parameters.Add(new NpgsqlParameter { Value = value });
        await command.ExecuteNonQueryAsync();
    }

    internal static async Task<OrganizationRow> OrganizationAsync(string connectionString)
    {
        var organization = TestRows.Organization();
        await SeedAsync(connectionString, organization);
        return organization;
    }

    internal static TournamentRow Tournament(Guid organizationId, int? maxPairs)
    {
        var tournament = TestRows.Tournament(organizationId, []);
        tournament.MaxPairs = maxPairs;
        return tournament;
    }

    internal static PlayerRow NewPlayer(Guid organizationId, int number, string? club = null) => new()
    {
        Id = Guid.NewGuid(),
        OrganizationId = organizationId,
        FirstName = $"First{number}",
        LastName = $"Last{number}",
        Email = $"player{number}@example.test",
        Club = club,
        IsActive = true,
        CreatedAtUtc = Created,
        UpdatedAtUtc = Created,
    };

    internal static UserRow User() => new()
    {
        Id = Guid.NewGuid(),
        Email = $"{Guid.NewGuid():N}@example.test",
        FullName = "Linked User",
        PasswordHash = "hash",
        Role = "admin",
        RoleId = "role002",
        IsActive = true,
        CreatedAtUtc = Created,
        UpdatedAtUtc = Created,
    };
}
