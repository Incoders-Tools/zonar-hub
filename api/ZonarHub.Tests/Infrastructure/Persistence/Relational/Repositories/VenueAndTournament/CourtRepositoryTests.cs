using Microsoft.EntityFrameworkCore;
using ZonarHub.Domain.Complexes;
using ZonarHub.Domain.Courts;
using ZonarHub.Infrastructure.Persistence.Relational;
using ZonarHub.Infrastructure.Persistence.Relational.Repositories.VenueAndTournament;
using ZonarHub.Infrastructure.Persistence.Relational.Rows;

namespace ZonarHub.Tests.Infrastructure.Persistence.Relational.Repositories.VenueAndTournament;

/// <summary>
/// The court store against PostgreSQL: every read carries the configuration and the sports; writes are tracked
/// until the unit of work saves and touch only the base columns, never the configuration.
/// </summary>
[Collection(PostgreSqlCollection.Name)]
public sealed class CourtRepositoryTests(PostgreSqlFixture fixture)
{
    [Theory]
    [InlineData("GetAll")]
    [InlineData("GetById")]
    [InlineData("ByComplex")]
    public async Task Reads_CarryTheConfigurationAndSports(string route)
    {
        var (connection, complex) = await ComplexAsync();
        var court = VenueData.Court(complex.Id, "Indoor");
        court.IsIndoor = true;
        court.SurfaceType = "hard";
        await VenueData.StoreAsync(
            connection, court,
            new CourtSportRow { CourtId = court.Id, SportId = VenueData.PadelSportId },
            new CourtSportRow { CourtId = court.Id, SportId = VenueData.TenisSportId });
        await using var context = VenueData.Context(connection);

        var read = await ReadAsync(new CourtRepository(context), route, court);

        Assert.Equal((court.Id, complex.Id, "Indoor", true, VenueData.Earlier), (read.Id.Value, read.ComplexId.Value, read.Name, read.IsActive, read.CreatedAtUtc));
        Assert.True(read.IsIndoor);
        Assert.Equal("hard", read.SurfaceType);
        Assert.Equal(new[] { VenueData.PadelSportId, VenueData.TenisSportId }.Order(), read.SportIds.Order());
    }

    [Theory]
    [InlineData("GetAll")]
    [InlineData("GetById")]
    [InlineData("ByComplex")]
    public async Task Reads_CourtWithoutConfiguration_UsesTheDefaults(string route)
    {
        var (connection, complex) = await ComplexAsync();
        var court = VenueData.Court(complex.Id, "Legacy");
        await VenueData.StoreAsync(connection, court);
        await using var context = VenueData.Context(connection);

        var read = await ReadAsync(new CourtRepository(context), route, court);

        Assert.False(read.IsIndoor);
        Assert.Null(read.SurfaceType);
        Assert.Empty(read.SportIds);
    }

    [Fact]
    public async Task GetAll_AndByComplex_OrderByName_AndByComplexKeepsToTheComplex()
    {
        var (connection, complex) = await ComplexAsync();
        var otherComplex = VenueData.Complex(complex.OrganizationId, "Other");
        var zulu = VenueData.Court(complex.Id, "Zulu");
        var alpha = VenueData.Court(complex.Id, "Alpha");
        alpha.IsActive = false;
        var foreign = VenueData.Court(otherComplex.Id, "Mike");
        await VenueData.StoreAsync(connection, otherComplex, zulu, alpha, foreign);
        await using var context = VenueData.Context(connection);
        var repository = new CourtRepository(context);
        Guid[] mine = [zulu.Id, alpha.Id, foreign.Id];

        var all = (await repository.GetAllAsync()).Where(c => mine.Contains(c.Id.Value)).Select(c => c.Name);
        var byComplex = (await repository.ListByComplexIdAsync(new ComplexId(complex.Id))).Select(c => c.Name);

        Assert.Equal(["Alpha", "Mike", "Zulu"], all);
        Assert.Equal(["Alpha", "Zulu"], byComplex);
    }

    [Fact]
    public async Task GetById_UnknownCourt_ReturnsNull()
    {
        await using var context = VenueData.Context(await fixture.DatabaseForAsync(GetType()));

        Assert.Null(await new CourtRepository(context).GetByIdAsync(new CourtId(Guid.NewGuid())));
    }

    [Fact]
    public async Task Add_IsTrackedUntilTheUnitOfWorkSaves_AndWritesOnlyTheBaseColumns()
    {
        var (connection, complex) = await ComplexAsync();
        var court = Court.Reconstitute(
            new CourtId(Guid.NewGuid()), new ComplexId(complex.Id), "New", false, VenueData.Now, true, "grass", [VenueData.PadelSportId]);
        await using var context = VenueData.Context(connection);

        await new CourtRepository(context).AddAsync(court);

        Assert.Null(await ReadStoredAsync(connection, court.Id.Value));
        Assert.Equal(1, await new EfUnitOfWork(context).SaveChangesAsync());
        var stored = await ReadStoredAsync(connection, court.Id.Value);
        Assert.Equal((complex.Id, "New", false, VenueData.Now, false, (string?)null), (stored!.ComplexId, stored.Name, stored.IsActive, stored.CreatedAtUtc, stored.IsIndoor, stored.SurfaceType));
        await using var verify = VenueData.Context(connection);
        Assert.False(await verify.CourtSports.AnyAsync(link => link.CourtId == court.Id.Value));
    }

    [Fact]
    public async Task Update_IsTrackedUntilTheUnitOfWorkSaves_AndKeepsTheConfiguration()
    {
        var (connection, complex) = await ComplexAsync();
        var row = VenueData.Court(complex.Id, "Old");
        row.IsIndoor = true;
        row.SurfaceType = "hard";
        await VenueData.StoreAsync(connection, row, new CourtSportRow { CourtId = row.Id, SportId = VenueData.PadelSportId });
        await using var context = VenueData.Context(connection);
        var repository = new CourtRepository(context);
        var court = (await repository.GetByIdAsync(new CourtId(row.Id)))!;
        Assert.True(court.Update("New", isActive: false).IsSuccess);

        repository.Update(court);

        Assert.Equal("Old", (await ReadStoredAsync(connection, row.Id))!.Name);
        Assert.Equal(1, await new EfUnitOfWork(context).SaveChangesAsync());
        var stored = await ReadStoredAsync(connection, row.Id);
        Assert.Equal(("New", false, true, "hard", VenueData.Earlier), (stored!.Name, stored.IsActive, stored.IsIndoor, stored.SurfaceType, stored.CreatedAtUtc));
        await using var verify = VenueData.Context(connection);
        Assert.True(await verify.CourtSports.AnyAsync(link => link.CourtId == row.Id));
    }

    [Fact]
    public async Task Update_TwiceInOneUnitOfWork_WritesTheLastValues()
    {
        var (connection, complex) = await ComplexAsync();
        var row = VenueData.Court(complex.Id, "Old");
        await VenueData.StoreAsync(connection, row);
        await using var context = VenueData.Context(connection);
        var repository = new CourtRepository(context);
        var court = (await repository.GetByIdAsync(new CourtId(row.Id)))!;

        court.Update("First", isActive: true);
        repository.Update(court);
        court.Update("Second", isActive: true);
        repository.Update(court);
        await new EfUnitOfWork(context).SaveChangesAsync();

        Assert.Equal("Second", (await ReadStoredAsync(connection, row.Id))!.Name);
    }

    [Fact]
    public async Task Remove_IsTrackedUntilTheUnitOfWorkSaves_AndCascadesTheSports()
    {
        var (connection, complex) = await ComplexAsync();
        var row = VenueData.Court(complex.Id);
        await VenueData.StoreAsync(connection, row, new CourtSportRow { CourtId = row.Id, SportId = VenueData.PadelSportId });
        await using var context = VenueData.Context(connection);
        var repository = new CourtRepository(context);
        var court = (await repository.GetByIdAsync(new CourtId(row.Id)))!;

        repository.Remove(court);

        Assert.NotNull(await ReadStoredAsync(connection, row.Id));
        await new EfUnitOfWork(context).SaveChangesAsync();
        Assert.Null(await ReadStoredAsync(connection, row.Id));
        await using var verify = VenueData.Context(connection);
        Assert.False(await verify.CourtSports.AnyAsync(link => link.CourtId == row.Id));
    }

    [Fact]
    public async Task Remove_AfterUpdateInOneUnitOfWork_DeletesTheCourt()
    {
        var (connection, complex) = await ComplexAsync();
        var row = VenueData.Court(complex.Id);
        await VenueData.StoreAsync(connection, row);
        await using var context = VenueData.Context(connection);
        var repository = new CourtRepository(context);
        var court = (await repository.GetByIdAsync(new CourtId(row.Id)))!;

        repository.Update(court);
        repository.Remove(court);
        await new EfUnitOfWork(context).SaveChangesAsync();

        Assert.Null(await ReadStoredAsync(connection, row.Id));
    }

    private static async Task<Court> ReadAsync(CourtRepository repository, string route, CourtRow court) => route switch
    {
        "GetById" => (await repository.GetByIdAsync(new CourtId(court.Id)))!,
        "ByComplex" => Assert.Single(await repository.ListByComplexIdAsync(new ComplexId(court.ComplexId))),
        _ => Assert.Single(await repository.GetAllAsync(), c => c.Id.Value == court.Id),
    };

    private async Task<(string Connection, ComplexRow Complex)> ComplexAsync()
    {
        var connection = await fixture.DatabaseForAsync(GetType());
        var organization = await VenueData.OrganizationAsync(connection);
        var complex = VenueData.Complex(organization.Id);
        await VenueData.StoreAsync(connection, complex);
        return (connection, complex);
    }

    private static async Task<CourtRow?> ReadStoredAsync(string connection, Guid id)
    {
        await using var context = VenueData.Context(connection);
        return await context.Courts.AsNoTracking().SingleOrDefaultAsync(c => c.Id == id);
    }
}
