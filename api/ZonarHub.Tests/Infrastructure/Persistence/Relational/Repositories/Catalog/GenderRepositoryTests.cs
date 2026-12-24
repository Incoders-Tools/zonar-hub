using Microsoft.EntityFrameworkCore;
using ZonarHub.Application.Abstractions;
using ZonarHub.Infrastructure.Persistence.Relational.Repositories.Catalog;
using ZonarHub.Tests.Common;
using static ZonarHub.Tests.Infrastructure.Persistence.Relational.Repositories.Catalog.CatalogDatabase;

namespace ZonarHub.Tests.Infrastructure.Persistence.Relational.Repositories.Catalog;

[Collection(PostgreSqlCollection.Name)]
public sealed class GenderRepositoryTests(PostgreSqlFixture fixture)
{
    private static readonly Guid Female = Guid.Parse("a1000000-0000-0000-0000-000000000002");

    private readonly TestClock _clock = new(Now);

    [Fact]
    public async Task GetAll_ReturnsEveryGenderOrderedBySortOrder()
    {
        await using var context = await OpenAsync(fixture, GetType());

        var genders = await new GenderRepository(context, _clock).GetAllAsync();

        Assert.Equal(await context.Genders.CountAsync(), genders.Count);
        Assert.Equal(genders.Select(g => g.SortOrder).Order(), genders.Select(g => g.SortOrder));
        Assert.Equal(
            [("male", true, true), ("female", true, true), ("mixed", false, true), ("unspecified", true, false)],
            genders.Where(g => g.SortOrder <= 4).Select(g => (g.Key, g.AppliesToPlayers, g.AppliesToTournaments)));
    }

    [Fact]
    public async Task GetById_ReturnsTheGender_OrNullWhenMissing()
    {
        await using var context = await OpenAsync(fixture, GetType());
        var repository = new GenderRepository(context, _clock);

        var female = await repository.GetByIdAsync(Female);

        Assert.Equal("Damas", female?.Name);
        Assert.Equal("female", female?.Key);
        Assert.Null(await repository.GetByIdAsync(Guid.NewGuid()));
    }

    [Fact]
    public async Task Add_StoresTheGenderAtOnce_AndReturnsIt()
    {
        await using var context = await OpenAsync(fixture, GetType());
        var gender = NewGender();

        var added = await new GenderRepository(context, _clock).AddAsync(gender);

        Assert.Equal(gender, added);
        Assert.Equal(gender, await ReadAsync(gender.Id));
    }

    [Fact]
    public async Task Add_WithATakenKey_Throws_AndLaterWritesStillWork()
    {
        await using var context = await OpenAsync(fixture, GetType());
        var repository = new GenderRepository(context, _clock);
        var duplicate = NewGender() with { Key = "female" };

        var refused = await Assert.ThrowsAsync<DbUpdateException>(() => repository.AddAsync(duplicate));
        var next = await repository.AddAsync(NewGender());

        AssertUniqueViolation(refused, "genders_key_key");
        Assert.Null(await ReadAsync(duplicate.Id));
        Assert.Equal(next, await ReadAsync(next.Id));
    }

    [Fact]
    public async Task Update_StoresTheFieldsWithTheClockTime_AndReturnsTheStoredGender()
    {
        var gender = await SeedAsync();
        await using var context = await OpenAsync(fixture, GetType());
        var request = new GenderDto(Guid.Empty, "Renamed", "renamed-" + Token(), false, 7, Now.AddYears(1), Now.AddYears(1), false, true);

        var updated = await new GenderRepository(context, _clock).UpdateAsync(gender.Id, request);

        var expected = new GenderDto(gender.Id, "Renamed", request.Key, false, 7, Created, Now, false, true);
        Assert.Equal(expected, updated);
        Assert.Equal(expected, await ReadAsync(gender.Id));
    }

    [Fact]
    public async Task Update_WhenMissing_ReturnsNull()
    {
        await using var context = await OpenAsync(fixture, GetType());

        Assert.Null(await new GenderRepository(context, _clock).UpdateAsync(Guid.NewGuid(), NewGender()));
    }

    [Fact]
    public async Task Update_WithATakenKey_ReturnsNull_AndChangesNothing()
    {
        var gender = await SeedAsync();
        await using var context = await OpenAsync(fixture, GetType());

        var updated = await new GenderRepository(context, _clock).UpdateAsync(gender.Id, gender with { Key = "female" });

        Assert.Null(updated);
        Assert.Equal(gender, await ReadAsync(gender.Id));
    }

    [Fact]
    public async Task Update_WhenTheStoreFails_ReturnsNull()
    {
        await using var context = await OpenMissingDatabaseAsync(fixture, GetType());

        Assert.Null(await new GenderRepository(context, _clock).UpdateAsync(Female, NewGender()));
    }

    [Fact]
    public async Task Delete_RemovesTheGender_AndReportsSuccessEvenWhenItWasMissing()
    {
        var gender = await SeedAsync();
        await using var context = await OpenAsync(fixture, GetType());
        var repository = new GenderRepository(context, _clock);

        Assert.True(await repository.DeleteAsync(gender.Id));
        Assert.Null(await ReadAsync(gender.Id));
        Assert.True(await repository.DeleteAsync(gender.Id));
    }

    [Fact]
    public async Task Delete_WhenTheStoreFails_ReturnsFalse()
    {
        await using var context = await OpenMissingDatabaseAsync(fixture, GetType());

        Assert.False(await new GenderRepository(context, _clock).DeleteAsync(Female));
    }

    private static GenderDto NewGender() =>
        new(Guid.NewGuid(), "Gender " + Token(), "g-" + Token(), true, 50, Created, Updated, AppliesToPlayers: true, AppliesToTournaments: false);

    private async Task<GenderDto> SeedAsync()
    {
        await using var context = await OpenAsync(fixture, GetType());
        return await new GenderRepository(context, _clock).AddAsync(NewGender());
    }

    private async Task<GenderDto?> ReadAsync(Guid id)
    {
        await using var context = await OpenAsync(fixture, GetType());
        return await new GenderRepository(context, _clock).GetByIdAsync(id);
    }
}
