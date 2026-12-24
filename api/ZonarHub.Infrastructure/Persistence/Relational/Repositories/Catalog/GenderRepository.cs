using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using ZonarHub.Application.Abstractions;
using ZonarHub.Infrastructure.Persistence.Relational.Rows;

namespace ZonarHub.Infrastructure.Persistence.Relational.Repositories.Catalog;

/// <summary>
/// The genders catalog. Writes run at once. A refused update returns <see langword="null"/> and a refused delete
/// returns <see langword="false"/>; a delete of a missing gender still returns <see langword="true"/>.
/// </summary>
internal sealed class GenderRepository(ZonarHubDbContext context, IClock clock) : IGenderRepository
{
    public async Task<IReadOnlyList<GenderDto>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        var rows = await context.Genders.AsNoTracking().OrderBy(g => g.SortOrder).ToListAsync(cancellationToken);
        return rows.Select(ToDto).ToList();
    }

    public async Task<GenderDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var row = await context.Genders.AsNoTracking().FirstOrDefaultAsync(g => g.Id == id, cancellationToken);
        return row is null ? null : ToDto(row);
    }

    public async Task<GenderDto> AddAsync(GenderDto gender, CancellationToken cancellationToken = default)
    {
        var row = new GenderRow
        {
            Id = gender.Id,
            Name = gender.Name,
            Key = gender.Key,
            IsActive = gender.IsActive,
            SortOrder = gender.SortOrder,
            AppliesToPlayers = gender.AppliesToPlayers,
            AppliesToTournaments = gender.AppliesToTournaments,
            CreatedAtUtc = gender.CreatedAtUtc,
            UpdatedAtUtc = gender.UpdatedAtUtc,
        };

        await context.InsertNowAsync(row, cancellationToken);
        return ToDto(row);
    }

    public async Task<GenderDto?> UpdateAsync(Guid id, GenderDto gender, CancellationToken cancellationToken = default)
    {
        var updatedAtUtc = clock.UtcNow;
        try
        {
            var updated = await context.Genders
                .Where(g => g.Id == id)
                .ExecuteUpdateAsync(
                    set => set
                        .SetProperty(g => g.Name, gender.Name)
                        .SetProperty(g => g.Key, gender.Key)
                        .SetProperty(g => g.IsActive, gender.IsActive)
                        .SetProperty(g => g.SortOrder, gender.SortOrder)
                        .SetProperty(g => g.AppliesToPlayers, gender.AppliesToPlayers)
                        .SetProperty(g => g.AppliesToTournaments, gender.AppliesToTournaments)
                        .SetProperty(g => g.UpdatedAtUtc, updatedAtUtc),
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
            await context.Genders.Where(g => g.Id == id).ExecuteDeleteAsync(cancellationToken);
            return true;
        }
        catch (DbException)
        {
            return false;
        }
    }

    private static GenderDto ToDto(GenderRow r) =>
        new(r.Id, r.Name, r.Key, r.IsActive, r.SortOrder, r.CreatedAtUtc, r.UpdatedAtUtc, r.AppliesToPlayers, r.AppliesToTournaments);
}
