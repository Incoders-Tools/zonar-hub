using Microsoft.EntityFrameworkCore;
using ZonarHub.Application.Abstractions;
using ZonarHub.Infrastructure.Persistence.Relational.Rows;

namespace ZonarHub.Infrastructure.Persistence.Relational.Repositories.Catalog;

/// <summary>
/// The tournament rules catalog. Writes run at once; updating or deleting a missing rule changes nothing.
/// </summary>
internal sealed class TournamentRuleRepository(ZonarHubDbContext context) : ITournamentRuleRepository
{
    public async Task<IReadOnlyList<TournamentRuleDto>> GetAllAsync(
        bool includeInactive,
        CancellationToken cancellationToken = default)
    {
        var rows = context.TournamentRules.AsNoTracking();
        if (!includeInactive)
        {
            rows = rows.Where(r => r.IsActive);
        }

        var list = await rows.OrderBy(r => r.SortOrder).ThenBy(r => r.Name).ToListAsync(cancellationToken);
        return list.Select(ToDto).ToList();
    }

    public async Task<TournamentRuleDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var row = await context.TournamentRules.AsNoTracking().FirstOrDefaultAsync(r => r.Id == id, cancellationToken);
        return row is null ? null : ToDto(row);
    }

    public async Task<TournamentRuleDto> AddAsync(
        TournamentRuleDto rule,
        CancellationToken cancellationToken = default)
    {
        var row = new TournamentRuleRow
        {
            Id = rule.Id,
            Name = rule.Name,
            NameEs = rule.NameEs,
            NameEn = rule.NameEn,
            NamePt = rule.NamePt,
            DescriptionEs = rule.DescriptionEs,
            DescriptionEn = rule.DescriptionEn,
            DescriptionPt = rule.DescriptionPt,
            SortOrder = rule.SortOrder,
            IsActive = rule.IsActive,
            CreatedAtUtc = rule.CreatedAt,
            UpdatedAtUtc = rule.UpdatedAt,
        };

        await context.InsertNowAsync(row, cancellationToken);
        return ToDto(row);
    }

    public async Task<TournamentRuleDto> UpdateAsync(
        TournamentRuleDto rule,
        CancellationToken cancellationToken = default)
    {
        await context.TournamentRules
            .Where(r => r.Id == rule.Id)
            .ExecuteUpdateAsync(
                set => set
                    .SetProperty(r => r.Name, rule.Name)
                    .SetProperty(r => r.NameEs, rule.NameEs)
                    .SetProperty(r => r.NameEn, rule.NameEn)
                    .SetProperty(r => r.NamePt, rule.NamePt)
                    .SetProperty(r => r.DescriptionEs, rule.DescriptionEs)
                    .SetProperty(r => r.DescriptionEn, rule.DescriptionEn)
                    .SetProperty(r => r.DescriptionPt, rule.DescriptionPt)
                    .SetProperty(r => r.SortOrder, rule.SortOrder)
                    .SetProperty(r => r.IsActive, rule.IsActive)
                    .SetProperty(r => r.CreatedAtUtc, rule.CreatedAt)
                    .SetProperty(r => r.UpdatedAtUtc, rule.UpdatedAt),
                cancellationToken);

        return rule;
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default) =>
        await context.TournamentRules.Where(r => r.Id == id).ExecuteDeleteAsync(cancellationToken);

    private static TournamentRuleDto ToDto(TournamentRuleRow row) => new(
        row.Id,
        row.Name,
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
