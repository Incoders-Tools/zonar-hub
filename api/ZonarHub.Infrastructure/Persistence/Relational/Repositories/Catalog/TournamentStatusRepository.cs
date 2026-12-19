using Microsoft.EntityFrameworkCore;
using ZonarHub.Application.Abstractions;
using ZonarHub.Infrastructure.Persistence.Relational.Rows;

namespace ZonarHub.Infrastructure.Persistence.Relational.Repositories.Catalog;

/// <summary>
/// The tournament statuses catalog. Writes run at once; updating or deleting a missing status changes nothing.
/// </summary>
internal sealed class TournamentStatusRepository(ZonarHubDbContext context) : ITournamentStatusRepository
{
    public async Task<IReadOnlyList<TournamentStatusDto>> GetAllAsync(
        bool includeInactive,
        CancellationToken cancellationToken = default)
    {
        var rows = context.TournamentStatuses.AsNoTracking();
        if (!includeInactive)
        {
            rows = rows.Where(s => s.IsActive);
        }

        var list = await rows.OrderBy(s => s.SortOrder).ThenBy(s => s.NameEs).ToListAsync(cancellationToken);
        return list.Select(ToDto).ToList();
    }

    public async Task<TournamentStatusDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var row = await context.TournamentStatuses.AsNoTracking().FirstOrDefaultAsync(s => s.Id == id, cancellationToken);
        return row is null ? null : ToDto(row);
    }

    public async Task<TournamentStatusDto?> GetByKeyAsync(string key, CancellationToken cancellationToken = default)
    {
        var normalized = key.Trim().ToLowerInvariant();
        var row = await context.TournamentStatuses.AsNoTracking()
            .FirstOrDefaultAsync(s => s.Key == normalized, cancellationToken);

        return row is null ? null : ToDto(row);
    }

    public async Task<TournamentStatusDto> AddAsync(
        TournamentStatusDto status,
        CancellationToken cancellationToken = default)
    {
        var row = new TournamentStatusRow
        {
            Id = status.Id,
            Key = status.Key,
            NameEs = status.NameEs,
            NameEn = status.NameEn,
            NamePt = status.NamePt,
            DescriptionEs = status.DescriptionEs,
            DescriptionEn = status.DescriptionEn,
            DescriptionPt = status.DescriptionPt,
            SortOrder = status.SortOrder,
            IsActive = status.IsActive,
            CreatedAtUtc = status.CreatedAt,
            UpdatedAtUtc = status.UpdatedAt,
        };

        await context.InsertNowAsync(row, cancellationToken);
        return ToDto(row);
    }

    public async Task<TournamentStatusDto> UpdateAsync(
        TournamentStatusDto status,
        CancellationToken cancellationToken = default)
    {
        await context.TournamentStatuses
            .Where(s => s.Id == status.Id)
            .ExecuteUpdateAsync(
                set => set
                    .SetProperty(s => s.Key, status.Key)
                    .SetProperty(s => s.NameEs, status.NameEs)
                    .SetProperty(s => s.NameEn, status.NameEn)
                    .SetProperty(s => s.NamePt, status.NamePt)
                    .SetProperty(s => s.DescriptionEs, status.DescriptionEs)
                    .SetProperty(s => s.DescriptionEn, status.DescriptionEn)
                    .SetProperty(s => s.DescriptionPt, status.DescriptionPt)
                    .SetProperty(s => s.SortOrder, status.SortOrder)
                    .SetProperty(s => s.IsActive, status.IsActive)
                    .SetProperty(s => s.CreatedAtUtc, status.CreatedAt)
                    .SetProperty(s => s.UpdatedAtUtc, status.UpdatedAt),
                cancellationToken);

        return status;
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default) =>
        await context.TournamentStatuses.Where(s => s.Id == id).ExecuteDeleteAsync(cancellationToken);

    private static TournamentStatusDto ToDto(TournamentStatusRow row) => new(
        row.Id,
        row.Key,
        row.NameEs,
        row.NameEn,
        row.NamePt,
        row.DescriptionEs,
        row.DescriptionEn,
        row.DescriptionPt,
        row.SortOrder,
        row.IsActive,
        row.CreatedAtUtc,
        row.UpdatedAtUtc);
}
