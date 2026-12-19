using Microsoft.EntityFrameworkCore;
using ZonarHub.Application.Abstractions;
using ZonarHub.Infrastructure.Persistence.Relational.Repositories.Catalog;
using ZonarHub.Tests.Common;
using static ZonarHub.Tests.Infrastructure.Persistence.Relational.Repositories.Catalog.CatalogDatabase;

namespace ZonarHub.Tests.Infrastructure.Persistence.Relational.Repositories.Catalog;

[Collection(PostgreSqlCollection.Name)]
public sealed class CategoryRepositoryTests(PostgreSqlFixture fixture)
{
    private static readonly Guid Promotional = Guid.Parse("b1000000-0000-0000-0000-000000000008");

    private readonly TestClock _clock = new(Now);

    [Fact]
    public async Task GetAll_ReturnsEveryCategoryOrderedBySortOrder_IncludingInactiveOnes()
    {
        await using var context = await OpenAsync(fixture, GetType());

        var categories = await new CategoryRepository(context, _clock).GetAllAsync();

        Assert.Equal(await context.Categories.CountAsync(), categories.Count);
        Assert.Equal(categories.Select(c => c.SortOrder).Order(), categories.Select(c => c.SortOrder));
        Assert.Equal(
            ["first", "second", "third", "fourth", "fifth", "sixth", "seventh", "promotional"],
            categories.Where(c => c.SortOrder <= 8).Select(c => c.Key));
    }

    [Fact]
    public async Task GetById_ReturnsTheCategory_OrNullWhenMissing()
    {
        await using var context = await OpenAsync(fixture, GetType());
        var repository = new CategoryRepository(context, _clock);

        var promotional = await repository.GetByIdAsync(Promotional);

        Assert.NotNull(promotional);
        Assert.Equal("Promocional", promotional.Name);
        Assert.Equal("Promo", promotional.ShortName);
        Assert.Equal(8, promotional.Level);
        Assert.False(promotional.IsActive);
        Assert.Null(await repository.GetByIdAsync(Guid.NewGuid()));
    }

    [Fact]
    public async Task Add_StoresTheCategoryAtOnce_AndReturnsIt()
    {
        await using var context = await OpenAsync(fixture, GetType());
        var category = NewCategory();

        var added = await new CategoryRepository(context, _clock).AddAsync(category);

        Assert.Equal(category, added);
        Assert.Equal(category, await ReadAsync(category.Id));
    }

    [Fact]
    public async Task Add_WithATakenKey_Throws_AndLaterWritesStillWork()
    {
        await using var context = await OpenAsync(fixture, GetType());
        var repository = new CategoryRepository(context, _clock);
        var duplicate = NewCategory() with { Key = "first" };

        var refused = await Assert.ThrowsAsync<DbUpdateException>(() => repository.AddAsync(duplicate));
        var next = await repository.AddAsync(NewCategory());

        AssertUniqueViolation(refused, "categories_key_key");
        Assert.Null(await ReadAsync(duplicate.Id));
        Assert.Equal(next, await ReadAsync(next.Id));
    }

    [Fact]
    public async Task Update_StoresTheFieldsWithTheClockTime_AndReturnsTheStoredCategory()
    {
        var category = await SeedAsync();
        await using var context = await OpenAsync(fixture, GetType());
        var request = new CategoryDto(Guid.Empty, "Renamed", "R", "renamed-" + Token(), 9, false, 12, Now.AddYears(1), Now.AddYears(1));

        var updated = await new CategoryRepository(context, _clock).UpdateAsync(category.Id, request);

        var expected = new CategoryDto(category.Id, "Renamed", "R", request.Key, 9, false, 12, Created, Now);
        Assert.Equal(expected, updated);
        Assert.Equal(expected, await ReadAsync(category.Id));
    }

    [Fact]
    public async Task Update_WhenMissing_ReturnsNull()
    {
        await using var context = await OpenAsync(fixture, GetType());

        Assert.Null(await new CategoryRepository(context, _clock).UpdateAsync(Guid.NewGuid(), NewCategory()));
    }

    [Fact]
    public async Task Update_WithATakenKey_ReturnsNull_AndChangesNothing()
    {
        var category = await SeedAsync();
        await using var context = await OpenAsync(fixture, GetType());

        var updated = await new CategoryRepository(context, _clock).UpdateAsync(category.Id, category with { Key = "first" });

        Assert.Null(updated);
        Assert.Equal(category, await ReadAsync(category.Id));
    }

    [Fact]
    public async Task Update_WhenTheStoreFails_ReturnsNull()
    {
        await using var context = await OpenMissingDatabaseAsync(fixture, GetType());

        Assert.Null(await new CategoryRepository(context, _clock).UpdateAsync(Promotional, NewCategory()));
    }

    [Fact]
    public async Task Delete_RemovesTheCategory_AndReportsSuccessEvenWhenItWasMissing()
    {
        var category = await SeedAsync();
        await using var context = await OpenAsync(fixture, GetType());
        var repository = new CategoryRepository(context, _clock);

        Assert.True(await repository.DeleteAsync(category.Id));
        Assert.Null(await ReadAsync(category.Id));
        Assert.True(await repository.DeleteAsync(category.Id));
    }

    [Fact]
    public async Task Delete_WhenTheStoreFails_ReturnsFalse()
    {
        await using var context = await OpenMissingDatabaseAsync(fixture, GetType());

        Assert.False(await new CategoryRepository(context, _clock).DeleteAsync(Promotional));
    }

    private static CategoryDto NewCategory() =>
        new(Guid.NewGuid(), "Category " + Token(), "C", "c-" + Token(), 20, true, 50, Created, Updated);

    private async Task<CategoryDto> SeedAsync()
    {
        await using var context = await OpenAsync(fixture, GetType());
        return await new CategoryRepository(context, _clock).AddAsync(NewCategory());
    }

    private async Task<CategoryDto?> ReadAsync(Guid id)
    {
        await using var context = await OpenAsync(fixture, GetType());
        return await new CategoryRepository(context, _clock).GetByIdAsync(id);
    }
}
