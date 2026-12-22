using Microsoft.EntityFrameworkCore;
using ZonarHub.Application.Abstractions;
using ZonarHub.Infrastructure.Persistence.Relational.Repositories.Catalog;
using static ZonarHub.Tests.Infrastructure.Persistence.Relational.Repositories.Catalog.CatalogDatabase;

namespace ZonarHub.Tests.Infrastructure.Persistence.Relational.Repositories.Catalog;

[Collection(PostgreSqlCollection.Name)]
public sealed class TournamentRuleRepositoryTests(PostgreSqlFixture fixture)
{
    private static readonly Guid ProSet = Guid.Parse("22222222-2222-2222-2222-000000000002");

    [Fact]
    public async Task GetAll_OrdersBySortOrderThenName_AndIncludesInactiveOnlyWhenAsked()
    {
        var sortOrder = 100 + Random.Shared.Next(1_000_000);
        var second = await SeedAsync(NewRule(sortOrder) with { Name = "Zeta format" });
        var first = await SeedAsync(NewRule(sortOrder) with { Name = "Alpha format" });
        var inactive = await SeedAsync(NewRule(sortOrder, isActive: false));
        await using var context = await OpenAsync(fixture, GetType());
        var repository = new TournamentRuleRepository(context);

        var all = await repository.GetAllAsync(includeInactive: true);
        var active = await repository.GetAllAsync(includeInactive: false);

        Assert.Equal(await context.TournamentRules.CountAsync(), all.Count);
        Assert.Equal(all.Select(r => r.SortOrder).Order(), all.Select(r => r.SortOrder));
        Assert.Equal([first, second], active.Where(r => r.SortOrder == sortOrder));
        Assert.Contains(inactive, all);
        Assert.All(active, r => Assert.True(r.IsActive));
        Assert.Equal(
            ["Best of 3 + super tie-break", "Pro Set 9 games", "Round Robin + Knockout"],
            active.Where(r => r.SortOrder <= 3).Select(r => r.Name));
    }

    [Fact]
    public async Task GetById_ReturnsTheRuleWithEveryField_OrNullWhenMissing()
    {
        await using var context = await OpenAsync(fixture, GetType());
        var repository = new TournamentRuleRepository(context);

        var rule = await repository.GetByIdAsync(ProSet);

        Assert.NotNull(rule);
        Assert.Equal("Pro Set 9 games", rule.Name);
        Assert.Equal(("Pro set a 9 juegos", "Pro Set 9 games", "Pro set de 9 games"), (rule.NameEs, rule.NameEn, rule.NamePt));
        Assert.Equal("A pro set to 9 games with a tie-break at 8-8.", rule.DescriptionEn);
        Assert.Equal("Un set largo a 9 juegos con tie-break en 8-8.", rule.DescriptionEs);
        Assert.Equal("Pro set até 9 games com tie-break em 8-8.", rule.DescriptionPt);
        Assert.Equal(2, rule.SortOrder);
        Assert.True(rule.IsActive);
        Assert.Null(await repository.GetByIdAsync(Guid.NewGuid()));
    }

    [Fact]
    public async Task Add_StoresTheRuleAtOnce_WithItsTimestamps()
    {
        await using var context = await OpenAsync(fixture, GetType());
        var rule = NewRule(70) with { DescriptionPt = null };

        var added = await new TournamentRuleRepository(context).AddAsync(rule);

        Assert.Equal(rule, added);
        Assert.Equal(rule, await ReadAsync(rule.Id));
    }

    [Fact]
    public async Task Add_WithATakenId_Throws()
    {
        await using var context = await OpenAsync(fixture, GetType());
        var duplicate = NewRule(70) with { Id = ProSet };

        var refused = await Assert.ThrowsAsync<DbUpdateException>(() => new TournamentRuleRepository(context).AddAsync(duplicate));

        AssertUniqueViolation(refused, "tournament_rules_pkey");
        Assert.Equal("Pro Set 9 games", (await ReadAsync(ProSet))?.Name);
    }

    [Fact]
    public async Task Update_StoresEveryField_AndReturnsTheRecord()
    {
        var rule = await SeedAsync(NewRule(70));
        await using var context = await OpenAsync(fixture, GetType());
        var changed = new TournamentRuleDto(rule.Id, "Short sets", "Sets cortos", null, "Sets curtos", null, "Short sets to 4", null, 71, false, Now, Now);

        var updated = await new TournamentRuleRepository(context).UpdateAsync(changed);

        Assert.Equal(changed, updated);
        Assert.Equal(changed, await ReadAsync(rule.Id));
    }

    [Fact]
    public async Task Update_WhenMissing_ReturnsTheRecord_AndStoresNothing()
    {
        await using var context = await OpenAsync(fixture, GetType());
        var missing = NewRule(70);

        Assert.Equal(missing, await new TournamentRuleRepository(context).UpdateAsync(missing));
        Assert.Null(await ReadAsync(missing.Id));
    }

    [Fact]
    public async Task Delete_RemovesTheRule_AndIgnoresAMissingOne()
    {
        var rule = await SeedAsync(NewRule(70));
        await using var context = await OpenAsync(fixture, GetType());
        var repository = new TournamentRuleRepository(context);

        await repository.DeleteAsync(rule.Id);
        await repository.DeleteAsync(rule.Id);

        Assert.Null(await ReadAsync(rule.Id));
    }

    private static TournamentRuleDto NewRule(int sortOrder, bool isActive = true) =>
        new(Guid.NewGuid(), "Rule " + Token(), "Regla " + Token(), "Rule", "Regra", "Regla", "Rule", "Regra", sortOrder, isActive, Created, Updated);

    private async Task<TournamentRuleDto> SeedAsync(TournamentRuleDto rule)
    {
        await using var context = await OpenAsync(fixture, GetType());
        return await new TournamentRuleRepository(context).AddAsync(rule);
    }

    private async Task<TournamentRuleDto?> ReadAsync(Guid id)
    {
        await using var context = await OpenAsync(fixture, GetType());
        return await new TournamentRuleRepository(context).GetByIdAsync(id);
    }
}
