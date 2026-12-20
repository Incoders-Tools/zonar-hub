using Microsoft.EntityFrameworkCore;
using ZonarHub.Application.Abstractions;
using ZonarHub.Domain.Complexes;
using ZonarHub.Domain.Organizations;
using ZonarHub.Infrastructure.Persistence.Relational;
using ZonarHub.Infrastructure.Persistence.Relational.Repositories.VenueAndTournament;

namespace ZonarHub.Tests.Infrastructure.Persistence.Relational.Repositories.VenueAndTournament;

/// <summary>
/// The complex store against PostgreSQL: reads carry the court count, the legacy writes keep their timing (add is
/// tracked, update and delete are immediate). The aggregate save lives in the SaveWithCourts part of this class.
/// </summary>
[Collection(PostgreSqlCollection.Name)]
public sealed partial class ComplexRepositoryTests(PostgreSqlFixture fixture)
{
    [Theory]
    [InlineData(3)]
    [InlineData(0)]
    public async Task GetById_ReadsTheComplexWithItsCourtCount_IncludingInactiveCourts(int courts)
    {
        var connection = await DatabaseAsync();
        var organization = await VenueData.OrganizationAsync(connection);
        var complex = VenueData.Complex(organization.Id, key: "north");
        complex.Location = "-34.6,-58.4";
        complex.Description = "Club";
        complex.SortOrder = 4;
        complex.Preponderance = 7;
        complex.LogoImagePath = "logo.png";
        complex.CoverImagePath = "cover.png";
        complex.LayoutDiagramPath = "layout.svg";
        complex.UpdatedAtUtc = VenueData.Now;
        var rows = Enumerable.Range(0, courts).Select(i => VenueData.Court(complex.Id, $"Court {i}")).ToList();
        rows.ForEach(court => court.IsActive = court.Name != "Court 0");

        await VenueData.StoreAsync(connection, [complex, .. rows]);
        await using var context = VenueData.Context(connection);

        var read = await Repository(context).GetByIdAsync(new ComplexId(complex.Id));

        Assert.NotNull(read);
        Assert.Equal(courts, read.CourtCount);
        Assert.Equal(organization.Id, read.OrganizationId.Value);
        Assert.Equal(
            ("Venue", "north", "Street 1", "-34.6,-58.4", "Club", 4, 7, "logo.png", "cover.png", "layout.svg", true),
            (read.Name, read.Key, read.Address, read.Location, read.Description, read.SortOrder, read.Preponderance,
                read.LogoImagePath, read.CoverImagePath, read.LayoutDiagramPath, read.IsActive));
        Assert.Equal((VenueData.Earlier, VenueData.Now), (read.CreatedAtUtc, read.UpdatedAtUtc));
        Assert.Equal(DateTimeKind.Utc, read.CreatedAtUtc.Kind);
    }

    [Fact]
    public async Task GetById_UnknownComplex_ReturnsNull()
    {
        await using var context = VenueData.Context(await DatabaseAsync());

        Assert.Null(await Repository(context).GetByIdAsync(new ComplexId(Guid.NewGuid())));
    }

    [Fact]
    public async Task ListByOrganization_ReturnsOnlyThatOrganization_OrderedByName_WithInactiveComplexesAndCourtCounts()
    {
        var connection = await DatabaseAsync();
        var organization = await VenueData.OrganizationAsync(connection);
        var other = await VenueData.OrganizationAsync(connection);
        var zeta = VenueData.Complex(organization.Id, "Zeta");
        var alpha = VenueData.Complex(organization.Id, "Alpha");
        alpha.IsActive = false;
        var foreign = VenueData.Complex(other.Id, "Beta");
        await VenueData.StoreAsync(
            connection, zeta, alpha, foreign, VenueData.Court(zeta.Id), VenueData.Court(zeta.Id), VenueData.Court(foreign.Id));
        await using var context = VenueData.Context(connection);

        var list = await Repository(context).ListByOrganizationAsync(new OrganizationId(organization.Id));

        Assert.Equal(["Alpha", "Zeta"], list.Select(c => c.Name));
        Assert.Equal([0, 2], list.Select(c => c.CourtCount));
        Assert.False(list[0].IsActive);
    }

    [Fact]
    public async Task Add_IsTrackedUntilTheUnitOfWorkSaves_AndStoresEveryColumn()
    {
        var connection = await DatabaseAsync();
        var organization = await VenueData.OrganizationAsync(connection);
        var complex = Complex.Create(
            new ComplexId(Guid.NewGuid()), new OrganizationId(organization.Id), " Venue ", "key", " Address ", "loc",
            "desc", 2, 3, "logo", "cover", "layout", VenueData.Now).Value;
        await using var context = VenueData.Context(connection);

        await Repository(context).AddAsync(complex);

        await using (var before = VenueData.Context(connection))
        {
            Assert.False(await before.Complexes.AnyAsync(c => c.Id == complex.Id.Value));
        }

        Assert.Equal(1, await new EfUnitOfWork(context).SaveChangesAsync());
        await using var verify = VenueData.Context(connection);
        var stored = await verify.Complexes.SingleAsync(c => c.Id == complex.Id.Value);
        Assert.Equal(
            (organization.Id, "Venue", "key", "Address", "loc", "desc", 2, 3, "logo", "cover", "layout", true, VenueData.Now, VenueData.Now),
            (stored.OrganizationId, stored.Name, stored.Key, stored.Address, stored.Location, stored.Description,
                stored.SortOrder, stored.Preponderance, stored.LogoImagePath, stored.CoverImagePath,
                stored.LayoutDiagramPath, stored.IsActive, stored.CreatedAtUtc, stored.UpdatedAtUtc));
    }

    [Fact]
    public async Task Update_WritesImmediately_TrimmingOptionalTextAndBlankingWhitespace_KeepingOwnerAndCreation()
    {
        var connection = await DatabaseAsync();
        var organization = await VenueData.OrganizationAsync(connection);
        var row = VenueData.Complex(organization.Id, key: "old");
        row.Description = "old";
        await VenueData.StoreAsync(connection, row);
        var changed = Complex.Reconstitute(
            new ComplexId(row.Id), new OrganizationId(Guid.NewGuid()), "Renamed", "  new-key ", "Avenue 2", "   ",
            " described ", 9, 8, " ", " cover.png ", null, false, VenueData.Now, VenueData.Now);
        await using var context = VenueData.Context(connection);

        await Repository(context).UpdateAsync(changed);

        await using var verify = VenueData.Context(connection);
        var stored = await verify.Complexes.SingleAsync(c => c.Id == row.Id);
        Assert.Equal(
            (organization.Id, "Renamed", "new-key", "Avenue 2", (string?)null, "described", 9, 8, (string?)null, "cover.png", (string?)null, false),
            (stored.OrganizationId, stored.Name, stored.Key, stored.Address, stored.Location, stored.Description,
                stored.SortOrder, stored.Preponderance, stored.LogoImagePath, stored.CoverImagePath,
                stored.LayoutDiagramPath, stored.IsActive));
        Assert.Equal((VenueData.Earlier, VenueData.Now), (stored.CreatedAtUtc, stored.UpdatedAtUtc));
        Assert.Empty(context.ChangeTracker.Entries());
    }

    [Fact]
    public async Task Update_KeyTakenInTheOrganization_RaisesConflictAndWritesNothing()
    {
        var connection = await DatabaseAsync();
        var organization = await VenueData.OrganizationAsync(connection);
        var taken = VenueData.Complex(organization.Id, "Taken", key: "taken");
        var row = VenueData.Complex(organization.Id, "Mine", key: "mine");
        await VenueData.StoreAsync(connection, taken, row);
        await using var context = VenueData.Context(connection);
        var repository = Repository(context);
        var changed = (await repository.GetByIdAsync(new ComplexId(row.Id)))!;
        var renamed = Complex.Reconstitute(
            changed.Id, changed.OrganizationId, "Renamed", "taken", changed.Address, null, null, 0, 0, null, null, null,
            true, changed.CreatedAtUtc, VenueData.Now);

        var error = await Assert.ThrowsAsync<PersistenceConflictException>(() => repository.UpdateAsync(renamed));

        Assert.Equal(PersistenceErrors.Conflict, error.Error);
        Assert.Contains("ix_complexes_key_org", error.Message);
        await using var verify = VenueData.Context(connection);
        Assert.Equal("Mine", (await verify.Complexes.SingleAsync(c => c.Id == row.Id)).Name);
    }

    [Fact]
    public async Task Update_AnotherStoreFailure_IsNotMappedToAConflict()
    {
        var connection = await DatabaseAsync();
        var organization = await VenueData.OrganizationAsync(connection);
        var row = VenueData.Complex(organization.Id);
        await VenueData.StoreAsync(connection, row);
        await using var context = VenueData.Context(connection);
        var tooLong = Complex.Reconstitute(
            new ComplexId(row.Id), new OrganizationId(organization.Id), new string('n', 201), null, "Street", null, null,
            0, 0, null, null, null, true, VenueData.Earlier, VenueData.Now);

        var error = await Assert.ThrowsAnyAsync<Exception>(() => Repository(context).UpdateAsync(tooLong));

        Assert.IsNotType<PersistenceConflictException>(error);
    }

    [Fact]
    public async Task Delete_RemovesTheComplexAndCascadesItsCourts()
    {
        var connection = await DatabaseAsync();
        var organization = await VenueData.OrganizationAsync(connection);
        var complex = VenueData.Complex(organization.Id);
        var court = VenueData.Court(complex.Id);
        await VenueData.StoreAsync(connection, complex, court);
        await using var context = VenueData.Context(connection);

        Assert.True(await Repository(context).DeleteAsync(new ComplexId(complex.Id)));

        await using var verify = VenueData.Context(connection);
        Assert.False(await verify.Complexes.AnyAsync(c => c.Id == complex.Id));
        Assert.False(await verify.Courts.AnyAsync(c => c.Id == court.Id));
    }

    [Fact]
    public async Task Delete_UnknownComplex_ReturnsFalse()
    {
        await using var context = VenueData.Context(await DatabaseAsync());

        Assert.False(await Repository(context).DeleteAsync(new ComplexId(Guid.NewGuid())));
    }

    private static ComplexRepository Repository(ZonarHubDbContext context) =>
        new(context, VenueData.Classifier, new VenueData.FixedClock(VenueData.Now));

    private Task<string> DatabaseAsync() => fixture.DatabaseForAsync(GetType());
}
