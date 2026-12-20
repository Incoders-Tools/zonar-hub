using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using ZonarHub.Application.Abstractions;
using ZonarHub.Infrastructure.Persistence.Relational.Rows;

namespace ZonarHub.Infrastructure.Persistence.Relational.Repositories.Catalog;

/// <summary>
/// The categories catalog. Writes run at once. A refused update returns <see langword="null"/> and a refused
/// delete returns <see langword="false"/>; a delete of a missing category still returns <see langword="true"/>.
/// </summary>
internal sealed class CategoryRepository(ZonarHubDbContext context, IClock clock) : ICategoryRepository
{
    public async Task<IReadOnlyList<CategoryDto>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        var rows = await context.Categories.AsNoTracking().OrderBy(c => c.SortOrder).ToListAsync(cancellationToken);
        return rows.Select(ToDto).ToList();
    }

    public async Task<CategoryDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var row = await context.Categories.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id, cancellationToken);
        return row is null ? null : ToDto(row);
    }

    public async Task<CategoryDto> AddAsync(CategoryDto category, CancellationToken cancellationToken = default)
    {
        var row = new CategoryRow
        {
            Id = category.Id,
            Name = category.Name,
            ShortName = category.ShortName,
            Key = category.Key,
            Level = category.Level,
            IsActive = category.IsActive,
            SortOrder = category.SortOrder,
            CreatedAtUtc = category.CreatedAtUtc,
            UpdatedAtUtc = category.UpdatedAtUtc,
        };

        await context.InsertNowAsync(row, cancellationToken);
        return ToDto(row);
    }

    public async Task<CategoryDto?> UpdateAsync(Guid id, CategoryDto category, CancellationToken cancellationToken = default)
    {
        var updatedAtUtc = clock.UtcNow;
        try
        {
            var updated = await context.Categories
                .Where(c => c.Id == id)
                .ExecuteUpdateAsync(
                    set => set
                        .SetProperty(c => c.Name, category.Name)
                        .SetProperty(c => c.ShortName, category.ShortName)
                        .SetProperty(c => c.Key, category.Key)
                        .SetProperty(c => c.Level, category.Level)
                        .SetProperty(c => c.IsActive, category.IsActive)
                        .SetProperty(c => c.SortOrder, category.SortOrder)
                        .SetProperty(c => c.UpdatedAtUtc, updatedAtUtc),
                    cancellationToken);

            return updated == 0 ? null : await GetByIdAsync(id, cancellationToken);
        }
        catch (DbException)
        {
            return null;
        }
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        try
        {
            await context.Categories.Where(c => c.Id == id).ExecuteDeleteAsync(cancellationToken);
            return true;
        }
        catch (DbException)
        {
            return false;
        }
    }

    private static CategoryDto ToDto(CategoryRow r) =>
        new(r.Id, r.Name, r.ShortName, r.Key, r.Level, r.IsActive, r.SortOrder, r.CreatedAtUtc, r.UpdatedAtUtc);
}
