using Microsoft.EntityFrameworkCore;
using ZonarHub.Application.Abstractions;
using ZonarHub.Infrastructure.Persistence.Relational.Rows;

namespace ZonarHub.Infrastructure.Persistence.Relational.Repositories.Catalog;

/// <summary>
/// The roles catalog. Writes are tracked and stored by <see cref="IUnitOfWork.SaveChangesAsync"/>.
/// </summary>
internal sealed class RoleRepository(ZonarHubDbContext context) : IRoleRepository
{
    public async Task<IReadOnlyList<RoleDefinition>> ListAsync(CancellationToken cancellationToken = default)
    {
        var rows = await context.Roles.AsNoTracking().OrderBy(r => r.Name).ToListAsync(cancellationToken);
        return rows.Select(ToModel).ToList();
    }

    public async Task<RoleDefinition?> GetByIdAsync(string id, CancellationToken cancellationToken = default)
    {
        var trimmed = id.Trim();
        var row = await context.Roles.AsNoTracking().FirstOrDefaultAsync(r => r.Id == trimmed, cancellationToken);
        return row is null ? null : ToModel(row);
    }

    public async Task<RoleDefinition?> GetByNameAsync(string name, CancellationToken cancellationToken = default)
    {
        var normalized = name.Trim().ToLowerInvariant();
        var row = await context.Roles.AsNoTracking().FirstOrDefaultAsync(r => r.Name == normalized, cancellationToken);
        return row is null ? null : ToModel(row);
    }

    public Task AddAsync(RoleDefinition role, CancellationToken cancellationToken = default)
    {
        context.Roles.Add(ToRow(role));
        return Task.CompletedTask;
    }

    public void Update(RoleDefinition role)
    {
        var row = ToRow(role);
        row.Id = row.Id.Trim();
        context.TrackPatch(
            row.Id,
            row,
            nameof(RoleRow.Name),
            nameof(RoleRow.Description),
            nameof(RoleRow.IsActive),
            nameof(RoleRow.UpdatedAtUtc));
    }

    public Task RemoveAsync(string id, CancellationToken cancellationToken = default)
    {
        var trimmed = id.Trim();
        context.TrackDelete(trimmed, () => new RoleRow { Id = trimmed });
        return Task.CompletedTask;
    }

    private static RoleDefinition ToModel(RoleRow row) => new(
        row.Id,
        row.Name,
        row.Description,
        row.IsActive,
        row.IsSystem,
        row.CreatedAtUtc,
        row.UpdatedAtUtc);

    private static RoleRow ToRow(RoleDefinition role) => new()
    {
        Id = role.Id,
        Name = role.Name,
        Description = role.Description,
        IsActive = role.IsActive,
        IsSystem = role.IsSystem,
        CreatedAtUtc = role.CreatedAtUtc,
        UpdatedAtUtc = role.UpdatedAtUtc,
    };
}
