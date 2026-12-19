using Microsoft.EntityFrameworkCore;
using ZonarHub.Application.Abstractions;
using ZonarHub.Infrastructure.Persistence.Relational.Repositories.Catalog;
using ZonarHub.Tests.Common;
using static ZonarHub.Tests.Infrastructure.Persistence.Relational.Repositories.Catalog.CatalogDatabase;

namespace ZonarHub.Tests.Infrastructure.Persistence.Relational.Repositories.Catalog;

[Collection(PostgreSqlCollection.Name)]
public sealed class TournamentModalityRepositoryTests(PostgreSqlFixture fixture)
{
    private static readonly Guid Doubles = Guid.Parse("550e8400-e29b-41d4-a716-446655440002");

    private readonly TestClock _clock = new(Now);

    [Fact]
    public async Task GetAll_OrdersBySortOrder_AndIncludesInactiveOnlyWhenAsked()
    {
        var inactive = await SeedAsync(isActive: false);
        await using var context = await OpenAsync(fixture, GetType());
        var repository = new TournamentModalityRepository(context, _clock);

        var all = await repository.GetAllAsync(includeInactive: true);
        var active = await repository.GetAllAsync(includeInactive: false);
        var activeShortcut = await repository.GetAllActiveAsync();

        Assert.Equal(await context.TournamentModalities.CountAsync(), all.Count);
        Assert.Contains(inactive, all);
        Assert.Equal(all.Select(m => m.SortOrder).Order(), all.Select(m => m.SortOrder));
        Assert.Equal(["single", "doubles", "teams"], active.Where(m => m.SortOrder <= 3).Select(m => m.Key));
        Assert.All(active, m => Assert.True(m.IsActive));
        Assert.DoesNotContain(inactive, active);
        Assert.Equal(active, activeShortcut);
    }

    [Fact]
    public async Task GetById_ReturnsTheModality_OrNullWhenMissing()
    {
        await using var context = await OpenAsync(fixture, GetType());
        var repository = new TournamentModalityRepository(context, _clock);

        Assert.Equal(
            new TournamentModalityDto(Doubles, "Parejas", "Doubles", "Duplas", "doubles", 2, true),
            await repository.GetByIdAsync(Doubles));
        Assert.Null(await repository.GetByIdAsync(Guid.NewGuid()));
    }

    [Fact]
    public async Task GetByKey_TrimsAndLowercasesTheKey_AndReturnsNullWhenMissing()
    {
        await using var context = await OpenAsync(fixture, GetType());
        var repository = new TournamentModalityRepository(context, _clock);

        Assert.Equal(Doubles, (await repository.GetByKeyAsync("  DOUBLES "))?.Id);
        Assert.Null(await repository.GetByKeyAsync("missing-" + Token()));
    }

    [Fact]
    public async Task Add_StoresTheModalityAtOnce_StampedWithTheClock()
    {
        await using var context = await OpenAsync(fixture, GetType());
        var modality = NewModality();

        var added = await new TournamentModalityRepository(context, _clock).AddAsync(modality);

        Assert.Equal(modality, added);
        Assert.Equal(modality, await ReadAsync(modality.Id));
        var row = await context.TournamentModalities.AsNoTracking().SingleAsync(m => m.Id == modality.Id);
        Assert.Equal(Now, row.CreatedAtUtc);
        Assert.Equal(Now, row.UpdatedAtUtc);
    }

    [Fact]
    public async Task Add_WithATakenKey_Throws()
    {
        await using var context = await OpenAsync(fixture, GetType());
        var duplicate = NewModality() with { Key = "doubles" };

        var refused = await Assert.ThrowsAsync<DbUpdateException>(
            () => new TournamentModalityRepository(context, _clock).AddAsync(duplicate));

        AssertUniqueViolation(refused, "tournament_modalities_key_key");
        Assert.Null(await ReadAsync(duplicate.Id));
    }

    [Fact]
    public async Task Update_StoresEveryField_KeepsTheTimestamps_AndReturnsTheRecord()
    {
        var modality = await SeedAsync();
        await using var context = await OpenAsync(fixture, GetType());
        var changed = new TournamentModalityDto(modality.Id, "Trios", "Trios", "Trios", "tr-" + Token(), 8, false);
        _clock.UtcNow = Now.AddHours(1);

        var updated = await new TournamentModalityRepository(context, _clock).UpdateAsync(changed);

        Assert.Equal(changed, updated);
        Assert.Equal(changed, await ReadAsync(modality.Id));
        var row = await context.TournamentModalities.AsNoTracking().SingleAsync(m => m.Id == modality.Id);
        Assert.Equal(Now, row.CreatedAtUtc);
        Assert.Equal(Now, row.UpdatedAtUtc);
    }

    [Fact]
    public async Task Update_WhenMissing_ReturnsTheRecord_AndStoresNothing()
    {
        await using var context = await OpenAsync(fixture, GetType());
        var missing = NewModality();

        Assert.Equal(missing, await new TournamentModalityRepository(context, _clock).UpdateAsync(missing));
        Assert.Null(await ReadAsync(missing.Id));
    }

    [Fact]
    public async Task Delete_RemovesTheModality_AndIgnoresAMissingOne()
    {
        var modality = await SeedAsync();
        await using var context = await OpenAsync(fixture, GetType());
        var repository = new TournamentModalityRepository(context, _clock);

        await repository.DeleteAsync(modality.Id);
        await repository.DeleteAsync(modality.Id);

        Assert.Null(await ReadAsync(modality.Id));
    }

    private static TournamentModalityDto NewModality(bool isActive = true) =>
        new(Guid.NewGuid(), "Modalidad", "Modality", "Modalidade", "m-" + Token(), 50, isActive);

    private async Task<TournamentModalityDto> SeedAsync(bool isActive = true)
    {
        await using var context = await OpenAsync(fixture, GetType());
        return await new TournamentModalityRepository(context, _clock).AddAsync(NewModality(isActive));
    }

    private async Task<TournamentModalityDto?> ReadAsync(Guid id)
    {
        await using var context = await OpenAsync(fixture, GetType());
        return await new TournamentModalityRepository(context, _clock).GetByIdAsync(id);
    }
}
