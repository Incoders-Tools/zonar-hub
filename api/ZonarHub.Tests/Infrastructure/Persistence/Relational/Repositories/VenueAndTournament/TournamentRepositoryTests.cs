using Microsoft.EntityFrameworkCore;
using ZonarHub.Domain.Complexes;
using ZonarHub.Domain.Organizations;
using ZonarHub.Domain.Sports;
using ZonarHub.Domain.Tournaments;
using ZonarHub.Infrastructure.Persistence.Relational;
using ZonarHub.Infrastructure.Persistence.Relational.Repositories.VenueAndTournament;
using ZonarHub.Infrastructure.Persistence.Relational.Rows;
using DomainTournament = ZonarHub.Domain.Tournaments.Tournament;
using TournamentStatus = ZonarHub.Domain.Tournaments.TournamentStatus;

namespace ZonarHub.Tests.Infrastructure.Persistence.Relational.Repositories.VenueAndTournament;

/// <summary>
/// The canonical tournament store against PostgreSQL: reads map the stored status, adds are tracked until the unit
/// of work saves and write only the canonical columns.
/// </summary>
[Collection(PostgreSqlCollection.Name)]
public sealed class TournamentRepositoryTests(PostgreSqlFixture fixture)
{
    [Theory]
    [InlineData("active", TournamentStatus.Active)]
    [InlineData("FINISHED", TournamentStatus.Finished)]
    [InlineData("cancelled", TournamentStatus.Cancelled)]
    [InlineData("upcoming", TournamentStatus.Upcoming)]
    [InlineData("registration_open", TournamentStatus.Upcoming)]
    [InlineData(null, TournamentStatus.Upcoming)]
    public async Task GetById_MapsTheRowAndItsStatus(string? status, TournamentStatus expected)
    {
        var connection = await fixture.DatabaseForAsync(GetType());
        var organization = await VenueData.OrganizationAsync(connection);
        var complex = VenueData.Complex(organization.Id);
        var row = Tournament(organization.Id, new DateOnly(2027, 1, 10));
        row.ComplexId = complex.Id;
        row.Key = "open";
        row.Status = status;
        row.RegistrationStartDate = new DateOnly(2026, 12, 1);
        row.RegistrationEndDate = new DateOnly(2027, 1, 5);
        await VenueData.StoreAsync(connection, complex, row);
        await using var context = VenueData.Context(connection);

        var read = await new TournamentRepository(context).GetByIdAsync(new TournamentId(row.Id));

        Assert.NotNull(read);
        Assert.Equal(expected, read.Status);
        Assert.Equal(
            (organization.Id, (Guid?)complex.Id, VenueData.PadelSportId, "Open", "open", true),
            (read.OrganizationId.Value, read.ComplexId?.Value, read.SportId.Value, read.Name, read.Key, read.IsActive));
        Assert.Equal(
            (new DateOnly(2027, 1, 10), new DateOnly(2027, 1, 12), (DateOnly?)new DateOnly(2026, 12, 1), (DateOnly?)new DateOnly(2027, 1, 5)),
            (read.StartDate, read.EndDate, read.RegistrationStartDate, read.RegistrationEndDate));
        Assert.Equal((VenueData.Earlier, VenueData.Now), (read.CreatedAtUtc, read.UpdatedAtUtc));
    }

    [Fact]
    public async Task GetById_TournamentWithoutComplex_HasNoComplex_AndUnknownIdReturnsNull()
    {
        var connection = await fixture.DatabaseForAsync(GetType());
        var organization = await VenueData.OrganizationAsync(connection);
        var row = Tournament(organization.Id, new DateOnly(2027, 1, 10));
        await VenueData.StoreAsync(connection, row);
        await using var context = VenueData.Context(connection);
        var repository = new TournamentRepository(context);

        Assert.Null((await repository.GetByIdAsync(new TournamentId(row.Id)))!.ComplexId);
        Assert.Null(await repository.GetByIdAsync(new TournamentId(Guid.NewGuid())));
    }

    [Fact]
    public async Task ListByOrganization_ReturnsOnlyThatOrganization_NewestStartFirst()
    {
        var connection = await fixture.DatabaseForAsync(GetType());
        var organization = await VenueData.OrganizationAsync(connection);
        var other = await VenueData.OrganizationAsync(connection);
        var early = Tournament(organization.Id, new DateOnly(2027, 1, 1), "Early");
        var late = Tournament(organization.Id, new DateOnly(2027, 6, 1), "Late");
        var foreign = Tournament(other.Id, new DateOnly(2027, 3, 1), "Foreign");
        await VenueData.StoreAsync(connection, early, late, foreign);
        await using var context = VenueData.Context(connection);

        var list = await new TournamentRepository(context).ListByOrganizationAsync(new OrganizationId(organization.Id));

        Assert.Equal(["Late", "Early"], list.Select(t => t.Name));
    }

    [Theory]
    [InlineData(TournamentStatus.Upcoming, "upcoming")]
    [InlineData(TournamentStatus.Active, "active")]
    [InlineData(TournamentStatus.Finished, "finished")]
    [InlineData(TournamentStatus.Cancelled, "cancelled")]
    public async Task Add_IsTrackedUntilTheUnitOfWorkSaves_WritingTheCanonicalColumnsAndStatus(TournamentStatus status, string stored)
    {
        var connection = await fixture.DatabaseForAsync(GetType());
        var organization = await VenueData.OrganizationAsync(connection);
        var complex = VenueData.Complex(organization.Id);
        await VenueData.StoreAsync(connection, complex);
        var tournament = DomainTournament.Reconstitute(
            new TournamentId(Guid.NewGuid()), new OrganizationId(organization.Id), new ComplexId(complex.Id),
            new SportId(VenueData.PadelSportId), "Cup", "cup-" + Guid.NewGuid().ToString("N"),
            new DateOnly(2027, 2, 1), new DateOnly(2027, 2, 3), new DateOnly(2027, 1, 1), new DateOnly(2027, 1, 20),
            status, false, VenueData.Earlier, VenueData.Now);
        await using var context = VenueData.Context(connection);

        await new TournamentRepository(context).AddAsync(tournament);

        Assert.Null(await ReadStoredAsync(connection, tournament.Id.Value));
        Assert.Equal(1, await new EfUnitOfWork(context).SaveChangesAsync());
        var row = (await ReadStoredAsync(connection, tournament.Id.Value))!;
        Assert.Equal(
            (organization.Id, (Guid?)complex.Id, VenueData.PadelSportId, "Cup", tournament.Key, stored, false),
            (row.OrganizationId, row.ComplexId, row.SportId, row.Name, row.Key, row.Status, row.IsActive));
        Assert.Equal(
            (new DateOnly(2027, 2, 1), new DateOnly(2027, 2, 3), (DateOnly?)new DateOnly(2027, 1, 1), (DateOnly?)new DateOnly(2027, 1, 20)),
            (row.StartDate, row.EndDate, row.RegistrationStartDate, row.RegistrationEndDate));
        Assert.Equal((VenueData.Earlier, VenueData.Now), (row.CreatedAtUtc, row.UpdatedAtUtc));
        Assert.Empty(row.SelectedCourtIds);
        Assert.False(row.IsPublic);
        Assert.Null(row.PublicSlug);
    }

    [Fact]
    public async Task Add_WithoutComplex_StoresNoComplex()
    {
        var connection = await fixture.DatabaseForAsync(GetType());
        var organization = await VenueData.OrganizationAsync(connection);
        var tournament = DomainTournament.Create(
            new TournamentId(Guid.NewGuid()), new OrganizationId(organization.Id), null, new SportId(VenueData.PadelSportId),
            "Open", new DateOnly(2027, 3, 1), new DateOnly(2027, 3, 2), VenueData.Now).Value;
        await using var context = VenueData.Context(connection);

        await new TournamentRepository(context).AddAsync(tournament);
        await new EfUnitOfWork(context).SaveChangesAsync();

        var row = (await ReadStoredAsync(connection, tournament.Id.Value))!;
        Assert.Null(row.ComplexId);
        Assert.Equal(("open", "upcoming"), (row.Key, row.Status));
    }

    private static TournamentRow Tournament(Guid organizationId, DateOnly start, string name = "Open")
    {
        var row = TestRows.Tournament(organizationId, []);
        row.Name = name;
        row.StartDate = start;
        row.EndDate = start.AddDays(2);
        row.CreatedAtUtc = VenueData.Earlier;
        row.UpdatedAtUtc = VenueData.Now;
        return row;
    }

    private static async Task<TournamentRow?> ReadStoredAsync(string connection, Guid id)
    {
        await using var context = VenueData.Context(connection);
        return await context.Tournaments.AsNoTracking().SingleOrDefaultAsync(t => t.Id == id);
    }
}
