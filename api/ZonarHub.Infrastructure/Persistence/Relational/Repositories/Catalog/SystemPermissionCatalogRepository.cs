using Microsoft.EntityFrameworkCore;
using ZonarHub.Application.Abstractions;
using ZonarHub.Infrastructure.Persistence.Relational.Rows;

namespace ZonarHub.Infrastructure.Persistence.Relational.Repositories.Catalog;

/// <summary>
/// The read-only permission catalog: modules with their tools, ordered by sort order and then key ignoring case.
/// </summary>
internal sealed class SystemPermissionCatalogRepository(ZonarHubDbContext context) : ISystemPermissionCatalogRepository
{
    public async Task<IReadOnlyList<SystemModuleDefinition>> ListModulesAsync(CancellationToken cancellationToken = default)
    {
        var modules = await context.SystemModules.AsNoTracking().ToListAsync(cancellationToken);
        var toolsByModuleId = (await context.SystemTools.AsNoTracking().ToListAsync(cancellationToken))
            .ToLookup(tool => tool.ModuleId);

        return Ordered(modules, module => module.SortOrder, module => module.Key)
            .Select(module => new SystemModuleDefinition(
                module.Id,
                module.Key,
                module.LabelKey,
                module.SortOrder,
                module.IsActive,
                Ordered(toolsByModuleId[module.Id], tool => tool.SortOrder, tool => tool.Key)
                    .Select(tool => ToDefinition(tool, module.Key))
                    .ToList()))
            .ToList();
    }

    public Task<IReadOnlyList<SystemToolDefinition>> ListToolsAsync(CancellationToken cancellationToken = default) =>
        ListToolsAsync(context.SystemTools.AsNoTracking(), cancellationToken);

    public async Task<IReadOnlyList<SystemToolDefinition>> ListToolsByKeysAsync(
        IReadOnlyCollection<string> toolKeys,
        CancellationToken cancellationToken = default)
    {
        if (toolKeys.Count == 0)
        {
            return [];
        }

        var requested = toolKeys.Select(key => key.ToLowerInvariant()).Distinct().ToList();
        return await ListToolsAsync(
            context.SystemTools.AsNoTracking().Where(tool => requested.Contains(tool.Key.ToLower())),
            cancellationToken);
    }

    private async Task<IReadOnlyList<SystemToolDefinition>> ListToolsAsync(
        IQueryable<SystemToolRow> tools,
        CancellationToken cancellationToken)
    {
        // Every tool references an existing module (fk_system_tools_module), so the join keeps every tool.
        var rows = await tools
            .Join(context.SystemModules, tool => tool.ModuleId, module => module.Id, (tool, module) => new { tool, module.Key })
            .ToListAsync(cancellationToken);

        return Ordered(rows, row => row.tool.SortOrder, row => row.tool.Key)
            .Select(row => ToDefinition(row.tool, row.Key))
            .ToList();
    }

    private static IEnumerable<T> Ordered<T>(IEnumerable<T> items, Func<T, int> sortOrder, Func<T, string> key) =>
        items.OrderBy(sortOrder).ThenBy(key, StringComparer.OrdinalIgnoreCase);

    private static SystemToolDefinition ToDefinition(SystemToolRow tool, string moduleKey) => new(
        tool.Id,
        tool.Key,
        moduleKey,
        tool.LabelKey,
        tool.Route,
        tool.SortOrder,
        tool.IsSystemAdminOnly,
        tool.IsActive);
}
