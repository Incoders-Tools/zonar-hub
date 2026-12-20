using Microsoft.EntityFrameworkCore;
using ZonarHub.Application.Abstractions;
using ZonarHub.Infrastructure.Persistence.Relational.Repositories.Catalog;
using static ZonarHub.Tests.Infrastructure.Persistence.Relational.Repositories.Catalog.CatalogDatabase;

namespace ZonarHub.Tests.Infrastructure.Persistence.Relational.Repositories.Catalog;

[Collection(PostgreSqlCollection.Name)]
public sealed class TournamentStatusRepositoryTests(PostgreSqlFixture fixture)
{
    private static readonly Guid InProgress = Guid.Parse("11111111-1111-1111-1111-000000000002");

    [Fact]
    public async Task GetAll_OrdersBySortOrderThenSpanishName_AndIncludesInactiveOnlyWhenAsked()
    {
        var sortOrder = 100 + Random.Shared.Next(1_000_000);
        var second = await SeedAsync(NewStatus(sortOrder) with { NameEs = "Zeta" });
        var first = await SeedAsync(NewStatus(sortOrder) with { NameEs = "Alfa" });
        var inactive = await SeedAsync(NewStatus(sortOrder, isActive: false));
        await using var context = await OpenAsync(fixture, GetType());
        var repository = new TournamentStatusRepository(context);

        var all = await repository.GetAllAsync(includeInactive: true);
        var active = await repository.GetAllAsync(includeInactive: false);

        Assert.Equal(await context.TournamentStatuses.CountAsync(), all.Count);
        Assert.Equal(all.Select(s => s.SortOrder).Order(), all.Select(s => s.SortOrder));
        Assert.Equal([first, second], active.Where(s => s.SortOrder == sortOrder));
        Assert.Contains(inactive, all);
        Assert.All(active, s => Assert.True(s.IsActive));
        Assert.Equal(
            ["registration_open", "in_progress", "finished", "cancelled"],
            active.Where(s => s.SortOrder <= 4).Select(s => s.Key));
    }

    [Fact]
    public async Task GetById_ReturnsTheStatusWithEveryField_OrNullWhenMissing()
    {
        await using var context = await OpenAsync(fixture, GetType());
        var repository = new TournamentStatusRepository(context);

        var status = await repository.GetByIdAsync(InProgress);

        Assert.NotNull(status);
        Assert.Equal("in_progress", status.Key);
        Assert.Equal(("En curso", "In progress", "Em andamento"), (status.NameEs, status.NameEn, status.NamePt));
        Assert.Equal(
            ("Torneo en progreso", "Tournament in progress", "Torneio em andamento"),
            (status.DescriptionEs, status.DescriptionEn, status.DescriptionPt));
        Assert.Equal(2, status.SortOrder);
        Assert.True(status.IsActive);
        Assert.Equal(new DateTime(2026, 12, 19, 0, 0, 0, DateTimeKind.Utc), status.CreatedAt);
        Assert.Null(await repository.GetByIdAsync(Guid.NewGuid()));
    }

    [Fact]
    public async Task GetByKey_TrimsAndLowercasesTheKey_AndReturnsNullWhenMissing()
    {
        await using var context = await OpenAsync(fixture, GetType());
        var repository = new TournamentStatusRepository(context);

        Assert.Equal(InProgress, (await repository.GetByKeyAsync(" IN_PROGRESS  "))?.Id);
        Assert.Null(await repository.GetByKeyAsync("missing_" + Token()));
    }

    [Fact]
    public async Task Add_StoresTheStatusAtOnce_WithItsTimestamps()
    {
        await using var context = await OpenAsync(fixture, GetType());
        var status = NewStatus(60) with { DescriptionEn = null };

        var added = await new TournamentStatusRepository(context).AddAsync(status);

        Assert.Equal(status, added);
        Assert.Equal(status, await ReadAsync(status.Id));
    }

    [Fact]
    public async Task Add_WithATakenKey_Throws()
    {
        await using var context = await OpenAsync(fixture, GetType());
        var duplicate = NewStatus(60) with { Key = "finished" };

        var refused = await Assert.ThrowsAsync<DbUpdateException>(
            () => new TournamentStatusRepository(context).AddAsync(duplicate));

        AssertUniqueViolation(refused, "tournament_statuses_key_key");
        Assert.Null(await ReadAsync(duplicate.Id));
    }

    [Fact]
    public async Task Update_StoresEveryField_AndReturnsTheRecord()
    {
        var status = await SeedAsync(NewStatus(60));
        await using var context = await OpenAsync(fixture, GetType());
        var changed = new TournamentStatusDto(
            status.Id, "s_" + Token(), "Pausado", "Paused", "Pausado", null, "Paused", null, 61, false, Now, Now);

        var updated = await new TournamentStatusRepository(context).UpdateAsync(changed);

        Assert.Equal(changed, updated);
        Assert.Equal(changed, await ReadAsync(status.Id));
    }

    [Fact]
    public async Task Update_WhenMissing_ReturnsTheRecord_AndStoresNothing()
    {
        await using var context = await OpenAsync(fixture, GetType());
        var missing = NewStatus(60);

        Assert.Equal(missing, await new TournamentStatusRepository(context).UpdateAsync(missing));
        Assert.Null(await ReadAsync(missing.Id));
    }

    [Fact]
    public async Task Delete_RemovesTheStatus_AndIgnoresAMissingOne()
    {
        var status = await SeedAsync(NewStatus(60));
        await using var context = await OpenAsync(fixture, GetType());
        var repository = new TournamentStatusRepository(context);

        await repository.DeleteAsync(status.Id);
        await repository.DeleteAsync(status.Id);

        Assert.Null(await ReadAsync(status.Id));
    }

    private static TournamentStatusDto NewStatus(int sortOrder, bool isActive = true) =>
        new(Guid.NewGuid(), "s_" + Token(), "Estado", "Status", "Estado", "Descripcion", "Description", "Descricao",
            sortOrder, isActive, Created, Updated);

    private async Task<TournamentStatusDto> SeedAsync(TournamentStatusDto status)
    {
        await using var context = await OpenAsync(fixture, GetType());
        return await new TournamentStatusRepository(context).AddAsync(status);
    }

    private async Task<TournamentStatusDto?> ReadAsync(Guid id)
    {
        await using var context = await OpenAsync(fixture, GetType());
        return await new TournamentStatusRepository(context).GetByIdAsync(id);
    }
}
