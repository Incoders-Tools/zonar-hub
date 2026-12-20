using Microsoft.EntityFrameworkCore;
using ZonarHub.Application.Abstractions;
using ZonarHub.Domain.Complexes;
using ZonarHub.Domain.Courts;
using ZonarHub.Infrastructure.Persistence.Relational.Rows;

namespace ZonarHub.Infrastructure.Persistence.Relational.Repositories.VenueAndTournament;

/// <summary>
/// EF Core store of courts. Reads carry the court configuration and its sports; writes are tracked and committed
/// by the unit of work. Writes touch only the base columns (id, complex, name, active flag, creation time): the
/// configuration (indoor flag, surface, sports) is owned by <see cref="IComplexRepository.SaveWithCourtsAsync"/>.
/// </summary>
internal sealed class CourtRepository(ZonarHubDbContext context) : ICourtRepository
{
    public Task<IReadOnlyList<Court>> GetAllAsync(CancellationToken cancellationToken = default) =>
        ReadAsync(context.Courts.OrderBy(c => c.Name), cancellationToken);

    public async Task<Court?> GetByIdAsync(CourtId id, CancellationToken cancellationToken = default) =>
        (await ReadAsync(context.Courts.Where(c => c.Id == id.Value), cancellationToken)).FirstOrDefault();

    public Task<IReadOnlyList<Court>> ListByComplexIdAsync(
        ComplexId complexId,
        CancellationToken cancellationToken = default) =>
        ReadAsync(context.Courts.Where(c => c.ComplexId == complexId.Value).OrderBy(c => c.Name), cancellationToken);

    public Task AddAsync(Court court, CancellationToken cancellationToken = default)
    {
        context.Courts.Add(new CourtRow
        {
            Id = court.Id.Value,
            ComplexId = court.ComplexId.Value,
            Name = court.Name,
            IsActive = court.IsActive,
            CreatedAtUtc = court.CreatedAtUtc,
        });

        return Task.CompletedTask;
    }

    public void Update(Court court)
    {
        var row = Track(court.Id.Value);
        row.ComplexId = court.ComplexId.Value;
        row.Name = court.Name;
        row.IsActive = court.IsActive;
        row.CreatedAtUtc = court.CreatedAtUtc;

        var entry = context.Entry(row);
        entry.Property(c => c.ComplexId).IsModified = true;
        entry.Property(c => c.Name).IsModified = true;
        entry.Property(c => c.IsActive).IsModified = true;
        entry.Property(c => c.CreatedAtUtc).IsModified = true;
    }

    public void Remove(Court court) => context.Courts.Remove(Track(court.Id.Value));

    /// <summary>The tracked row of this court, or an attached stub carrying only its key.</summary>
    private CourtRow Track(Guid id)
    {
        if (context.Courts.Local.FirstOrDefault(c => c.Id == id) is { } tracked)
            return tracked;

        var stub = new CourtRow { Id = id };
        context.Courts.Attach(stub);
        return stub;
    }

    private async Task<IReadOnlyList<Court>> ReadAsync(IQueryable<CourtRow> courts, CancellationToken cancellationToken)
    {
        var rows = await courts.AsNoTracking().ToListAsync(cancellationToken);
        var ids = rows.Select(c => c.Id).ToArray();
        var sports = (await context.CourtSports
                .AsNoTracking()
                .Where(link => ids.Contains(link.CourtId))
                .ToListAsync(cancellationToken))
            .ToLookup(link => link.CourtId, link => link.SportId);

        return rows
            .Select(row => Court.Reconstitute(
                new CourtId(row.Id),
                new ComplexId(row.ComplexId),
                row.Name,
                row.IsActive,
                row.CreatedAtUtc,
                row.IsIndoor,
                row.SurfaceType,
                sports[row.Id].ToArray()))
            .ToList();
    }
}
