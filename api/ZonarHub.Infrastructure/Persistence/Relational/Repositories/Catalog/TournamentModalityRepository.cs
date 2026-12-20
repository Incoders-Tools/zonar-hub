using Microsoft.EntityFrameworkCore;
using ZonarHub.Application.Abstractions;
using ZonarHub.Infrastructure.Persistence.Relational.Rows;

namespace ZonarHub.Infrastructure.Persistence.Relational.Repositories.Catalog;

/// <summary>
/// The tournament modalities catalog. Writes run at once; updating or deleting a missing modality changes nothing.
/// The record carries no timestamps: an insert stamps both with the clock and an update leaves them unchanged.
/// </summary>
internal sealed class TournamentModalityRepository(ZonarHubDbContext context, IClock clock) : ITournamentModalityRepository
{
    public async Task<IReadOnlyList<TournamentModalityDto>> GetAllAsync(
        bool includeInactive,
        CancellationToken cancellationToken = default)
    {
        var rows = context.TournamentModalities.AsNoTracking();
        if (!includeInactive)
        {
            rows = rows.Where(m => m.IsActive);
        }

        var list = await rows.OrderBy(m => m.SortOrder).ToListAsync(cancellationToken);
        return list.Select(ToDto).ToList();
    }

    public Task<IReadOnlyList<TournamentModalityDto>> GetAllActiveAsync(CancellationToken cancellationToken = default)
        => GetAllAsync(includeInactive: false, cancellationToken);

    public async Task<TournamentModalityDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var row = await context.TournamentModalities.AsNoTracking().FirstOrDefaultAsync(m => m.Id == id, cancellationToken);
        return row is null ? null : ToDto(row);
    }

    public async Task<TournamentModalityDto?> GetByKeyAsync(string key, CancellationToken cancellationToken = default)
    {
        var normalized = key.Trim().ToLowerInvariant();
        var row = await context.TournamentModalities.AsNoTracking()
            .FirstOrDefaultAsync(m => m.Key == normalized, cancellationToken);

        return row is null ? null : ToDto(row);
    }

    public async Task<TournamentModalityDto> AddAsync(
        TournamentModalityDto modality,
        CancellationToken cancellationToken = default)
    {
        var nowUtc = clock.UtcNow;
        var row = new TournamentModalityRow
        {
            Id = modality.Id,
            NameEs = modality.NameEs,
            NameEn = modality.NameEn,
            NamePt = modality.NamePt,
            Key = modality.Key,
            SortOrder = modality.SortOrder,
            IsActive = modality.IsActive,
            CreatedAtUtc = nowUtc,
            UpdatedAtUtc = nowUtc,
        };

        await context.InsertNowAsync(row, cancellationToken);
        return ToDto(row);
    }

    public async Task<TournamentModalityDto> UpdateAsync(
        TournamentModalityDto modality,
        CancellationToken cancellationToken = default)
    {
        await context.TournamentModalities
            .Where(m => m.Id == modality.Id)
            .ExecuteUpdateAsync(
                set => set
                    .SetProperty(m => m.NameEs, modality.NameEs)
                    .SetProperty(m => m.NameEn, modality.NameEn)
                    .SetProperty(m => m.NamePt, modality.NamePt)
                    .SetProperty(m => m.Key, modality.Key)
                    .SetProperty(m => m.SortOrder, modality.SortOrder)
                    .SetProperty(m => m.IsActive, modality.IsActive),
                cancellationToken);

        return modality;
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default) =>
        await context.TournamentModalities.Where(m => m.Id == id).ExecuteDeleteAsync(cancellationToken);

    private static TournamentModalityDto ToDto(TournamentModalityRow row) => new(
        row.Id,
        row.NameEs,
        row.NameEn,
        row.NamePt,
        row.Key,
        row.SortOrder,
        row.IsActive);
}
