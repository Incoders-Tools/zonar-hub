using Microsoft.EntityFrameworkCore;
using ZonarHub.Application.Abstractions;
using ZonarHub.Domain.Draws.Results;
using ZonarHub.Domain.Sports;
using ZonarHub.Infrastructure.Persistence.Relational;
using ZonarHub.Infrastructure.Persistence.Relational.Repositories.Catalog;
using static ZonarHub.Tests.Infrastructure.Persistence.Relational.Repositories.Catalog.CatalogDatabase;

namespace ZonarHub.Tests.Infrastructure.Persistence.Relational.Repositories.Catalog;

[Collection(PostgreSqlCollection.Name)]
public sealed class SportRepositoryTests(PostgreSqlFixture fixture)
{
    private static readonly Guid Single = Guid.Parse("550e8400-e29b-41d4-a716-446655440001");
    private static readonly Guid Doubles = Guid.Parse("550e8400-e29b-41d4-a716-446655440002");

    [Fact]
    public async Task GetById_ReturnsTheSeededSportWithEveryField()
    {
        await using var context = await OpenAsync(fixture, GetType());

        var sport = await new SportRepository(context).GetByIdAsync(new SportId(TestRows.PadelSportId));

        Assert.NotNull(sport);
        Assert.Equal("Padel", sport.Name);
        Assert.Equal("padel", sport.Key);
        Assert.Equal("padel", sport.Icon);
        Assert.Equal(SportIconSource.Svg, sport.IconSource);
        Assert.Equal(1, sport.SortOrder);
        Assert.True(sport.IsActive);
        Assert.Equal(ScoringKind.Sets, sport.ScoringKind);
        Assert.Equal(DateTimeKind.Utc, sport.CreatedAtUtc.Kind);
    }

    [Fact]
    public async Task ScoringKind_IsStoredOnAddAndUpdate_AndTheSeedsScoreFootballAndRugbyInGoals()
    {
        var sport = NewSport("Handball", "hb-" + Token());
        await SeedAsync(sport);
        await using var context = await OpenAsync(fixture, GetType());
        Assert.Equal(ScoringKind.Sets, (await ReadAsync(sport.Id))!.ScoringKind);
        Assert.Equal("sets", (await context.Sports.AsNoTracking().SingleAsync(s => s.Id == sport.Id.Value)).ScoringKind);

        new SportRepository(context).Update(Sport.Reconstitute(
            sport.Id, "Handball", sport.Key, "icon", SportIconSource.Svg, [Single], 1, true, Created, Now, ScoringKind.Goals));
        await new EfUnitOfWork(context).SaveChangesAsync();

        Assert.Equal(ScoringKind.Goals, (await ReadAsync(sport.Id))!.ScoringKind);
        var repository = new SportRepository(context);
        Assert.Equal(ScoringKind.Goals, (await repository.GetByKeyAsync("futbol"))!.ScoringKind);
        Assert.Equal(ScoringKind.Goals, (await repository.GetByKeyAsync("rugby"))!.ScoringKind);
        Assert.Equal(ScoringKind.Sets, (await repository.GetByKeyAsync("tenis"))!.ScoringKind);
    }

    [Fact]
    public async Task GetById_WhenMissing_ReturnsNull()
    {
        await using var context = await OpenAsync(fixture, GetType());

        Assert.Null(await new SportRepository(context).GetByIdAsync(new SportId(Guid.NewGuid())));
    }

    [Fact]
    public async Task GetByKey_LowercasesAndTrimsTheKey()
    {
        await using var context = await OpenAsync(fixture, GetType());
        var repository = new SportRepository(context);

        var sport = await repository.GetByKeyAsync("  TENIS ");

        Assert.Equal("tenis", sport?.Key);
        Assert.Null(await repository.GetByKeyAsync("missing-" + Token()));
    }

    [Fact]
    public async Task GetByIds_ReturnsEachExistingSportOnce()
    {
        await using var context = await OpenAsync(fixture, GetType());
        var repository = new SportRepository(context);
        var padel = new SportId(TestRows.PadelSportId);

        var sports = await repository.GetByIdsAsync([padel, padel, new SportId(Guid.NewGuid())]);

        Assert.Equal("padel", Assert.Single(sports).Key);
        Assert.Empty(await repository.GetByIdsAsync([]));
    }

    [Fact]
    public async Task Add_IsStoredBySaveChanges_WithItsModalities()
    {
        await using var context = await OpenAsync(fixture, GetType());
        var sport = NewSport("Squash", "sq-" + Token(), sortOrder: 40, isActive: false, iconSource: SportIconSource.Unicode);

        await new SportRepository(context).AddAsync(sport);

        Assert.Null(await ReadAsync(sport.Id));
        await new EfUnitOfWork(context).SaveChangesAsync();
        var stored = await ReadAsync(sport.Id);
        Assert.NotNull(stored);
        Assert.Equal(sport.Key, stored.Key);
        Assert.Equal(SportIconSource.Unicode, stored.IconSource);
        Assert.Equal([Single, Doubles], stored.ModalityIds);
        Assert.False(stored.IsActive);
        Assert.Equal(Created, stored.CreatedAtUtc);
        Assert.Equal(Updated, stored.UpdatedAtUtc);
    }

    [Fact]
    public async Task Add_WithATakenKey_IsRefusedBySportsKeyKey_AndStoresNothing()
    {
        await using var context = await OpenAsync(fixture, GetType());
        var sport = NewSport("Padel again", "padel");

        await new SportRepository(context).AddAsync(sport);
        var refused = await Assert.ThrowsAsync<DbUpdateException>(() => new EfUnitOfWork(context).SaveChangesAsync());

        AssertUniqueViolation(refused, "sports_key_key");
        Assert.Null(await ReadAsync(sport.Id));
    }

    [Fact]
    public async Task List_FiltersByNameIgnoringCase_OrdersBySortOrderThenName_AndPages()
    {
        var tag = Token();
        await SeedAsync(
            NewSport($"Beta {tag}", "b-" + tag, sortOrder: 1),
            NewSport($"ALPHA {tag}", "a-" + tag, sortOrder: 1),
            NewSport($"Gamma {tag}", "g-" + tag, sortOrder: 0, isActive: false));
        await using var context = await OpenAsync(fixture, GetType());
        var repository = new SportRepository(context);

        var all = await repository.ListAsync(new SportQuery(tag.ToUpperInvariant(), null, 1, int.MaxValue));
        var secondPage = await repository.ListAsync(new SportQuery(tag, null, 2, 2));
        var firstPageFromZero = await repository.ListAsync(new SportQuery(tag, null, 0, 2));
        var active = await repository.ListAsync(new SportQuery($" *{tag}% ", true, 1, 10));

        Assert.Equal(3, all.TotalCount);
        Assert.Equal([$"Gamma {tag}", $"ALPHA {tag}", $"Beta {tag}"], all.Items.Select(s => s.Name));
        Assert.Equal(3, secondPage.TotalCount);
        Assert.Equal([$"Beta {tag}"], secondPage.Items.Select(s => s.Name));
        Assert.Equal([$"Gamma {tag}", $"ALPHA {tag}"], firstPageFromZero.Items.Select(s => s.Name));
        Assert.Equal(2, active.TotalCount);
        Assert.All(active.Items, s => Assert.True(s.IsActive));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    [InlineData("*%")]
    public async Task List_WithoutASearchTerm_DoesNotFilterByName(string? nameContains)
    {
        await using var context = await OpenAsync(fixture, GetType());

        var (items, totalCount) = await new SportRepository(context).ListAsync(new SportQuery(nameContains, null, 1, int.MaxValue));

        Assert.Equal(await context.Sports.CountAsync(), totalCount);
        Assert.Equal(totalCount, items.Count);
    }

    [Fact]
    public async Task Update_StoresTheChangedFields_ButNotTheKeyOrCreationTime()
    {
        var sport = NewSport("Hockey", "hk-" + Token());
        await SeedAsync(sport);
        await using var context = await OpenAsync(fixture, GetType());
        var changed = Sport.Reconstitute(
            sport.Id, "Field hockey", "other-key", "🏑", SportIconSource.Unicode, [Doubles], 9, false, Now, Now);

        new SportRepository(context).Update(changed);
        await new EfUnitOfWork(context).SaveChangesAsync();

        var stored = await ReadAsync(sport.Id);
        Assert.NotNull(stored);
        Assert.Equal("Field hockey", stored.Name);
        Assert.Equal(sport.Key, stored.Key);
        Assert.Equal("🏑", stored.Icon);
        Assert.Equal(SportIconSource.Unicode, stored.IconSource);
        Assert.Equal([Doubles], stored.ModalityIds);
        Assert.Equal(9, stored.SortOrder);
        Assert.False(stored.IsActive);
        Assert.Equal(Created, stored.CreatedAtUtc);
        Assert.Equal(Now, stored.UpdatedAtUtc);
    }

    [Fact]
    public async Task Update_OfASportAddedInTheSameScope_StoresTheUpdatedValues()
    {
        await using var context = await OpenAsync(fixture, GetType());
        var repository = new SportRepository(context);
        var sport = NewSport("Draft", "dr-" + Token());

        await repository.AddAsync(sport);
        repository.Update(Sport.Reconstitute(
            sport.Id, "Final", sport.Key, "icon", SportIconSource.Svg, [Single], 3, true, Created, Now));
        await new EfUnitOfWork(context).SaveChangesAsync();

        var stored = await ReadAsync(sport.Id);
        Assert.Equal("Final", stored?.Name);
        Assert.Equal(Now, stored?.UpdatedAtUtc);
    }

    [Fact]
    public async Task Remove_DeletesTheSportOnSaveChanges()
    {
        var sport = NewSport("Curling", "cu-" + Token());
        await SeedAsync(sport);
        await using var context = await OpenAsync(fixture, GetType());

        new SportRepository(context).Remove(sport);
        Assert.NotNull(await ReadAsync(sport.Id));
        await new EfUnitOfWork(context).SaveChangesAsync();

        Assert.Null(await ReadAsync(sport.Id));
    }

    [Fact]
    public async Task Remove_OfASportAddedInTheSameScope_StoresNothing()
    {
        await using var context = await OpenAsync(fixture, GetType());
        var repository = new SportRepository(context);
        var sport = NewSport("Ephemeral", "ep-" + Token());

        await repository.AddAsync(sport);
        repository.Remove(sport);
        var written = await new EfUnitOfWork(context).SaveChangesAsync();

        Assert.Equal(0, written);
        Assert.Null(await ReadAsync(sport.Id));
    }

    private static Sport NewSport(
        string name,
        string key,
        int sortOrder = 10,
        bool isActive = true,
        SportIconSource iconSource = SportIconSource.Svg) =>
        Sport.Reconstitute(
            new SportId(Guid.NewGuid()), name, key, "icon", iconSource, [Single, Doubles], sortOrder, isActive, Created, Updated);

    private async Task SeedAsync(params Sport[] sports)
    {
        await using var context = await OpenAsync(fixture, GetType());
        var repository = new SportRepository(context);
        foreach (var sport in sports)
        {
            await repository.AddAsync(sport);
        }

        await new EfUnitOfWork(context).SaveChangesAsync();
    }

    private async Task<Sport?> ReadAsync(SportId id)
    {
        await using var context = await OpenAsync(fixture, GetType());
        return await new SportRepository(context).GetByIdAsync(id);
    }
}
