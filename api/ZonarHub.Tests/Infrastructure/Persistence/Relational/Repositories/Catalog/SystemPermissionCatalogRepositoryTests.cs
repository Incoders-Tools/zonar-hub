using ZonarHub.Application.Abstractions;
using ZonarHub.Infrastructure.Persistence.Relational.Repositories.Catalog;
using ZonarHub.Infrastructure.Persistence.Relational.Rows;
using static ZonarHub.Tests.Infrastructure.Persistence.Relational.Repositories.Catalog.CatalogDatabase;

namespace ZonarHub.Tests.Infrastructure.Persistence.Relational.Repositories.Catalog;

[Collection(PostgreSqlCollection.Name)]
public sealed class SystemPermissionCatalogRepositoryTests(PostgreSqlFixture fixture)
{
    private const int CustomSortOrder = 1000;

    [Fact]
    public async Task ListModules_ReturnsTheSeededModulesInOrder_EachWithItsOrderedTools()
    {
        await using var context = await OpenAsync(fixture, GetType());

        var modules = (await new SystemPermissionCatalogRepository(context).ListModulesAsync())
            .Where(m => m.SortOrder < CustomSortOrder)
            .ToList();

        Assert.Equal(["dashboard", "circuit", "catalog", "system"], modules.Select(m => m.Key));
        var circuit = modules[1];
        Assert.Equal("module_circuit", circuit.Id);
        Assert.Equal("admin.permissions.module.circuit", circuit.LabelKey);
        Assert.Equal(2, circuit.SortOrder);
        Assert.True(circuit.IsActive);
        Assert.Equal(
            ["tournaments", "tournament-eligibility-profiles", "tournament-rules", "registrations", "players", "teams", "draw-planner"],
            circuit.Tools.Select(t => t.Key));
        Assert.All(circuit.Tools, t => Assert.Equal("circuit", t.ModuleKey));
        var roles = Assert.Single(modules[3].Tools, t => t.Key == "roles");
        Assert.Equal(new SystemToolDefinition("tool_roles", "roles", "system", "admin.roles", "/admin/system/roles", 2, true, true), roles);
    }

    [Fact]
    public async Task ListModules_OrdersToolsBySortOrderThenKeyIgnoringCase_AndGivesAModuleWithoutToolsNone()
    {
        var (withTools, withoutTools, _) = await SeedModulesAsync();
        await using var context = await OpenAsync(fixture, GetType());

        var modules = await new SystemPermissionCatalogRepository(context).ListModulesAsync();

        Assert.Equal(
            [$"c-{withTools}", $"a-{withTools}", $"B-{withTools}"],
            Assert.Single(modules, m => m.Key == withTools).Tools.Select(t => t.Key));
        Assert.Empty(Assert.Single(modules, m => m.Key == withoutTools).Tools);
    }

    [Fact]
    public async Task ListTools_ReturnsEveryToolWithItsModuleKey_OrderedBySortOrderThenKeyIgnoringCase()
    {
        var (withTools, _, _) = await SeedModulesAsync();
        await using var context = await OpenAsync(fixture, GetType());

        var tools = await new SystemPermissionCatalogRepository(context).ListToolsAsync();

        Assert.Equal(context.SystemTools.Count(), tools.Count);
        Assert.Equal(tools.Select(t => t.SortOrder).Order(), tools.Select(t => t.SortOrder));
        Assert.Equal(["complexes", "dashboard", "tournaments", "users"], tools.Where(t => t.SortOrder == 1).Select(t => t.Key));
        Assert.Equal(["catalog", "dashboard", "circuit", "system"], tools.Where(t => t.SortOrder == 1).Select(t => t.ModuleKey));
        Assert.Equal(
            [$"a-{withTools}", $"B-{withTools}"],
            tools.Where(t => t.SortOrder == CustomSortOrder + 1 && t.ModuleKey == withTools).Select(t => t.Key));
    }

    [Fact]
    public async Task ListToolsByKeys_MatchesKeysIgnoringCase_AndSkipsUnknownOnes()
    {
        var (withTools, _, routeless) = await SeedModulesAsync();
        await using var context = await OpenAsync(fixture, GetType());

        var tools = await new SystemPermissionCatalogRepository(context)
            .ListToolsByKeysAsync([$"B-{withTools}".ToLowerInvariant(), "SETTINGS", "settings", "unknown-" + Token()]);

        Assert.Equal(["settings", $"B-{withTools}"], tools.Select(t => t.Key));
        Assert.Equal(new SystemToolDefinition(routeless, $"B-{withTools}", withTools, "label", null, CustomSortOrder + 1, false, false), tools[1]);
    }

    [Fact]
    public async Task ListToolsByKeys_WithNoKeys_ReturnsNone()
    {
        await using var context = await OpenAsync(fixture, GetType());

        Assert.Empty(await new SystemPermissionCatalogRepository(context).ListToolsByKeysAsync([]));
    }

    /// <summary>
    /// A module with three tools sharing sort orders and differing in case, and a module without tools.
    /// </summary>
    private async Task<(string WithTools, string WithoutTools, string RoutelessToolId)> SeedModulesAsync()
    {
        var withTools = "m" + Token();
        var withoutTools = "m" + Token();
        var routelessToolId = "tool_" + Token();
        await using var context = await OpenAsync(fixture, GetType());
        context.SystemModules.AddRange(Module(withTools), Module(withoutTools));
        var routeless = Tool(routelessToolId, $"B-{withTools}", withTools, CustomSortOrder + 1);
        routeless.Route = null;
        routeless.IsActive = false;
        context.SystemTools.AddRange(
            routeless,
            Tool("tool_" + Token(), $"a-{withTools}", withTools, CustomSortOrder + 1),
            Tool("tool_" + Token(), $"c-{withTools}", withTools, CustomSortOrder));
        await context.SaveChangesAsync();

        return (withTools, withoutTools, routelessToolId);
    }

    private static SystemModuleRow Module(string key) => new()
    {
        Id = "module_" + key,
        Key = key,
        LabelKey = "label",
        SortOrder = CustomSortOrder,
        IsActive = true,
        CreatedAtUtc = Created,
        UpdatedAtUtc = Created,
    };

    private static SystemToolRow Tool(string id, string key, string moduleKey, int sortOrder) => new()
    {
        Id = id,
        Key = key,
        ModuleId = "module_" + moduleKey,
        LabelKey = "label",
        Route = "/route",
        SortOrder = sortOrder,
        IsSystemAdminOnly = false,
        IsActive = true,
        CreatedAtUtc = Created,
        UpdatedAtUtc = Created,
    };

}
