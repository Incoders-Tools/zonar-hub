using Npgsql;
using ZonarHub.Infrastructure.Persistence.Relational.Repositories.Registrations;
using ZonarHub.Infrastructure.Persistence.Relational.Rows;
using static ZonarHub.Tests.Infrastructure.Persistence.Relational.Repositories.Registrations.RegistrationTestData;

namespace ZonarHub.Tests.Infrastructure.Persistence.Relational.Repositories.Registrations;

/// <summary>Dashboard registration count (D1): the organization's active tournament registrations; a database failure is 0.</summary>
[Collection(PostgreSqlCollection.Name)]
public sealed class RegistrationReadRepositoryTests(PostgreSqlFixture fixture)
{
    [Fact]
    public async Task CountByOrganization_CountsOnlyTheOrganizationsActiveRegistrations()
    {
        var db = await fixture.DatabaseForAsync(GetType());
        var organization = await OrganizationAsync(db);
        var other = await OrganizationAsync(db);
        var tournament = Tournament(organization.Id, null);
        var foreignTournament = Tournament(other.Id, null);
        await SeedAsync(db, tournament, foreignTournament,
            Registration(tournament, "pending", true), Registration(tournament, "confirmed", true),
            Registration(tournament, "waitlisted", true), Registration(tournament, "rejected", false),
            Registration(tournament, "cancelled", false), Registration(foreignTournament, "confirmed", true));
        await using var context = Context(db);

        var repository = new RegistrationReadRepository(context);

        Assert.Equal(3, await repository.CountByOrganizationAsync(organization.Id));
        Assert.Equal(0, await repository.CountByOrganizationAsync(Guid.NewGuid()));
    }

    [Fact]
    public async Task CountByOrganization_DatabaseFailure_IsZero()
    {
        var missing = new NpgsqlConnectionStringBuilder(await fixture.DatabaseForAsync(GetType())) { Database = "zonarhub_missing" };
        await using var context = Context(missing.ConnectionString);

        Assert.Equal(0, await new RegistrationReadRepository(context).CountByOrganizationAsync(Guid.NewGuid()));
    }

    private static TournamentRegistrationRow Registration(TournamentRow tournament, string status, bool isActive) => new()
    {
        Id = Guid.NewGuid(),
        TournamentId = tournament.Id,
        OrganizationId = tournament.OrganizationId,
        Status = status,
        Source = "admin",
        PaymentStatus = "not_required",
        IsActive = isActive,
        CreatedAtUtc = Created,
        UpdatedAtUtc = Created,
    };
}
