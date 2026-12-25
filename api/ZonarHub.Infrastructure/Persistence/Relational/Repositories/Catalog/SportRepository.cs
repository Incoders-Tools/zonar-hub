using Microsoft.EntityFrameworkCore;
using System.Text.Json;
using ZonarHub.Application.Abstractions;
using ZonarHub.Application.Features.TournamentDraws;
using ZonarHub.Domain.Draws.Results;
using ZonarHub.Domain.Sports;
using ZonarHub.Infrastructure.Persistence.Relational.Rows;

namespace ZonarHub.Infrastructure.Persistence.Relational.Repositories.Catalog;

/// <summary>
/// The sports catalog. Writes are tracked and stored by <see cref="IUnitOfWork.SaveChangesAsync"/>.
/// </summary>
internal sealed class SportRepository(ZonarHubDbContext context) : ISportRepository
{
    public async Task<Sport?> GetByIdAsync(SportId id, CancellationToken cancellationToken = default)
    {
        var row = await context.Sports.AsNoTracking().FirstOrDefaultAsync(s => s.Id == id.Value, cancellationToken);
        return row is null ? null : ToDomain(row);
    }

    public async Task<Sport?> GetByKeyAsync(string key, CancellationToken cancellationToken = default)
    {
        var normalized = key.ToLowerInvariant().Trim();
        var row = await context.Sports.AsNoTracking().FirstOrDefaultAsync(s => s.Key == normalized, cancellationToken);
        return row is null ? null : ToDomain(row);
    }

    public async Task<IReadOnlyList<Sport>> GetByIdsAsync(
        IEnumerable<SportId> ids,
        CancellationToken cancellationToken = default)
    {
        var values = ids.Select(id => id.Value).Distinct().ToList();
        if (values.Count == 0)
        {
            return Array.Empty<Sport>();
        }

        var rows = await context.Sports.AsNoTracking().Where(s => values.Contains(s.Id)).ToListAsync(cancellationToken);
        return rows.Select(ToDomain).ToList();
    }

    public async Task<(IReadOnlyList<Sport> Items, int TotalCount)> ListAsync(
        SportQuery query,
        CancellationToken cancellationToken = default)
    {
        var rows = context.Sports.AsNoTracking();

        if (CatalogRowWrites.ContainsTerm(query.NameContains) is { } name)
        {
            rows = rows.Where(s => s.Name.ToLower().Contains(name));
        }

        if (query.IsActive is { } isActive)
        {
            rows = rows.Where(s => s.IsActive == isActive);
        }

        var totalCount = await rows.CountAsync(cancellationToken);
        var page = await rows
            .OrderBy(s => s.SortOrder)
            .ThenBy(s => s.Name)
            .Page(query.Page, query.PageSize)
            .ToListAsync(cancellationToken);

        return (page.Select(ToDomain).ToList(), totalCount);
    }

    public Task AddAsync(Sport sport, CancellationToken cancellationToken = default)
    {
        context.Sports.Add(ToRow(sport));
        return Task.CompletedTask;
    }

    public void Update(Sport sport) =>
        context.TrackPatch(
            sport.Id.Value,
            ToRow(sport),
            nameof(SportRow.Name),
            nameof(SportRow.Icon),
            nameof(SportRow.IconSource),
            nameof(SportRow.ModalityIds),
            nameof(SportRow.SortOrder),
            nameof(SportRow.ScoringKind),
            nameof(SportRow.IsActive),
            nameof(SportRow.UpdatedAtUtc));

    public void Remove(Sport sport) =>
        context.TrackDelete(sport.Id.Value, () => new SportRow { Id = sport.Id.Value });

    private static Sport ToDomain(SportRow r) =>
        Sport.Reconstitute(
            new SportId(r.Id),
            r.Name,
            r.Key,
            r.Icon,
            Enum.Parse<SportIconSource>(r.IconSource, ignoreCase: true),
            r.ModalityIds,
            r.SortOrder,
            r.IsActive,
            r.CreatedAtUtc,
            r.UpdatedAtUtc,
            DrawWireNames.TryParse(r.ScoringKind, out ScoringKind kind)
                ? kind
                : throw new JsonException($"Unknown stored scoring_kind '{r.ScoringKind}'."));

    private static SportRow ToRow(Sport s) => new()
    {
        Id = s.Id.Value,
        Name = s.Name,
        Key = s.Key,
        Icon = s.Icon,
        IconSource = s.IconSource.ToString().ToLowerInvariant(),
        ModalityIds = s.ModalityIds.ToList(),
        SortOrder = s.SortOrder,
        ScoringKind = s.ScoringKind.ToWireName(),
        IsActive = s.IsActive,
        CreatedAtUtc = s.CreatedAtUtc,
        UpdatedAtUtc = s.UpdatedAtUtc,
    };
}
