using Microsoft.EntityFrameworkCore;
using ZonarHub.Application.Abstractions;
using ZonarHub.Application.Features.Complexes.SaveWithCourts;
using ZonarHub.Domain.Complexes;
using ZonarHub.Domain.Organizations;
using ZonarHub.Infrastructure.Persistence.Relational.Rows;

namespace ZonarHub.Infrastructure.Persistence.Relational.Repositories.VenueAndTournament;

/// <summary>
/// EF Core store of complexes. Reads carry the complex's court count. <see cref="AddAsync"/> is tracked and
/// committed by the unit of work; <see cref="UpdateAsync"/>, <see cref="DeleteAsync"/> and
/// <see cref="SaveWithCourtsAsync"/> write immediately.
/// </summary>
internal sealed class ComplexRepository(
    ZonarHubDbContext context,
    IDatabaseErrorClassifier classifier,
    IClock clock) : IComplexRepository
{
    /// <summary>
    /// Saves the complex, its listed courts with their sports and the listed court deletions in one transaction;
    /// any refusal or store failure leaves every row unchanged. Refusals (unknown organization, a complex or court
    /// owned elsewhere, missing names, duplicate or overlapping ids, a deletion outside the complex) raise a
    /// <see cref="PersistenceConflictException"/> with <see cref="ComplexAggregateErrors.Invalid"/>; unique and foreign
    /// key violations raise one with <see cref="ComplexAggregateErrors.Conflict"/>.
    /// </summary>
    public async Task<SavedComplexWithCourtsData> SaveWithCourtsAsync(
        SaveComplexWithCourtsData data,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(data);

        var trackedBefore = context.ChangeTracker.Entries().Select(e => e.Entity).ToHashSet(ReferenceEqualityComparer.Instance);
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            var saved = await WriteAggregateAsync(data, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return saved;
        }
        catch (DbUpdateException exception)
            when (StoreRefusals.Conflict(classifier, exception, ComplexAggregateErrors.Conflict) is { } conflict)
        {
            throw conflict;
        }
        finally
        {
            // The aggregate is written already (or rolled back): nothing it loaded or changed may reach a later save.
            foreach (var entry in context.ChangeTracker.Entries().Where(e => !trackedBefore.Contains(e.Entity)).ToList())
            {
                entry.State = EntityState.Detached;
            }
        }
    }

    public async Task<Complex?> GetByIdAsync(ComplexId id, CancellationToken cancellationToken = default)
    {
        var read = await WithCourtCount(context.Complexes.Where(c => c.Id == id.Value))
            .FirstOrDefaultAsync(cancellationToken);

        return read is null ? null : ToDomain(read.Complex, read.CourtCount);
    }

    public async Task<IReadOnlyList<Complex>> ListByOrganizationAsync(
        OrganizationId organizationId,
        CancellationToken cancellationToken = default)
    {
        var reads = await WithCourtCount(context.Complexes
                .Where(c => c.OrganizationId == organizationId.Value)
                .OrderBy(c => c.Name))
            .ToListAsync(cancellationToken);

        return reads.Select(read => ToDomain(read.Complex, read.CourtCount)).ToList();
    }

    public Task AddAsync(Complex complex, CancellationToken cancellationToken = default)
    {
        context.Complexes.Add(ToRow(complex));
        return Task.CompletedTask;
    }

    public async Task UpdateAsync(Complex complex, CancellationToken cancellationToken = default)
    {
        try
        {
            await context.Complexes
                .Where(c => c.Id == complex.Id.Value)
                .ExecuteUpdateAsync(
                    setters => setters
                        .SetProperty(c => c.Name, complex.Name)
                        .SetProperty(c => c.Key, NormalizeOptional(complex.Key))
                        .SetProperty(c => c.Address, complex.Address)
                        .SetProperty(c => c.Location, NormalizeOptional(complex.Location))
                        .SetProperty(c => c.Description, NormalizeOptional(complex.Description))
                        .SetProperty(c => c.SortOrder, complex.SortOrder)
                        .SetProperty(c => c.Preponderance, complex.Preponderance)
                        .SetProperty(c => c.LogoImagePath, NormalizeOptional(complex.LogoImagePath))
                        .SetProperty(c => c.CoverImagePath, NormalizeOptional(complex.CoverImagePath))
                        .SetProperty(c => c.LayoutDiagramPath, NormalizeOptional(complex.LayoutDiagramPath))
                        .SetProperty(c => c.IsActive, complex.IsActive)
                        .SetProperty(c => c.UpdatedAtUtc, complex.UpdatedAtUtc),
                    cancellationToken);
        }
        catch (Exception exception)
            when (StoreRefusals.Conflict(classifier, exception, PersistenceErrors.Conflict) is { } conflict)
        {
            throw conflict;
        }
    }

    /// <summary>Deletes the complex (its courts cascade); false when no complex has this id.</summary>
    public async Task<bool> DeleteAsync(ComplexId id, CancellationToken cancellationToken = default) =>
        await context.Complexes.Where(c => c.Id == id.Value).ExecuteDeleteAsync(cancellationToken) > 0;

    private async Task<SavedComplexWithCourtsData> WriteAggregateAsync(
        SaveComplexWithCourtsData data,
        CancellationToken cancellationToken)
    {
        if (!await context.Organizations.AnyAsync(o => o.Id == data.OrganizationId, cancellationToken))
            throw StoreRefusals.Refused("invalid organization id");

        var complexId = data.ComplexId ?? Guid.NewGuid();
        if (data.Courts is null || data.DeleteCourtIds is null)
            throw StoreRefusals.Refused("invalid aggregate payload");
        if (string.IsNullOrWhiteSpace(data.Name) || string.IsNullOrWhiteSpace(data.Address))
            throw StoreRefusals.Refused("complex name and address required");

        var complex = await context.Complexes.FirstOrDefaultAsync(c => c.Id == complexId, cancellationToken);
        if (complex is not null && complex.OrganizationId != data.OrganizationId)
            throw StoreRefusals.Refused("complex belongs to another organization");

        var deleteIds = data.DeleteCourtIds.ToArray();
        if (deleteIds.Any(id => id == Guid.Empty) || deleteIds.Distinct().Count() != deleteIds.Length)
            throw StoreRefusals.Refused("duplicate or null delete id");

        var now = clock.UtcNow;
        if (complex is null)
        {
            complex = new ComplexRow { Id = complexId, OrganizationId = data.OrganizationId, CreatedAtUtc = now };
            context.Complexes.Add(complex);
        }

        complex.Name = data.Name.Trim();
        complex.Address = data.Address.Trim();
        complex.Location = data.Location;
        complex.IsActive = data.IsActive;
        complex.Key = data.Key;
        complex.SortOrder = data.SortOrder;
        complex.Preponderance = data.Preponderance;
        complex.Description = data.Description;
        complex.LogoImagePath = data.LogoImagePath;
        complex.CoverImagePath = data.CoverImagePath;
        complex.LayoutDiagramPath = data.LayoutDiagramPath;
        complex.UpdatedAtUtc = now;

        var courtIds = await WriteCourtsAsync(complexId, data.Courts, deleteIds, now, cancellationToken);
        await DeleteCourtsAsync(complexId, deleteIds, cancellationToken);

        await context.SaveChangesAsync(cancellationToken);
        var courtCount = await context.Courts.CountAsync(c => c.ComplexId == complexId, cancellationToken);

        return new SavedComplexWithCourtsData(complexId, courtCount, courtIds);
    }

    private async Task<List<Guid>> WriteCourtsAsync(
        Guid complexId,
        IReadOnlyList<SaveCourtData> courts,
        Guid[] deleteIds,
        DateTime now,
        CancellationToken cancellationToken)
    {
        var courtIds = new List<Guid>();
        foreach (var court in courts)
        {
            if (court is null || string.IsNullOrWhiteSpace(court.Name))
                throw StoreRefusals.Refused("court name required");

            var courtId = court.Id ?? Guid.NewGuid();
            if (courtIds.Contains(courtId) || deleteIds.Contains(courtId))
                throw StoreRefusals.Refused("duplicate or overlapping court id");

            courtIds.Add(courtId);
        }

        var existing = await context.Courts
            .Where(c => courtIds.Contains(c.Id))
            .ToDictionaryAsync(c => c.Id, cancellationToken);
        if (existing.Values.Any(c => c.ComplexId != complexId))
            throw StoreRefusals.Refused("court belongs to another complex");

        var replacedSports = courts
            .Select((court, index) => (court.SportIds, Id: courtIds[index]))
            .Where(court => court.SportIds is not null)
            .Select(court => court.Id)
            .ToArray();
        var currentSports = await context.CourtSports
            .Where(link => replacedSports.Contains(link.CourtId))
            .ToListAsync(cancellationToken);

        for (var index = 0; index < courts.Count; index++)
        {
            var court = courts[index];
            if (!existing.TryGetValue(courtIds[index], out var row))
            {
                row = new CourtRow { Id = courtIds[index], ComplexId = complexId, CreatedAtUtc = now };
                context.Courts.Add(row);
            }

            row.Name = court.Name.Trim();
            row.IsActive = court.IsActive;
            row.SurfaceType = court.SurfaceType;
            row.IsIndoor = court.IsIndoor;

            if (court.SportIds is { } sportIds)
            {
                ReplaceSports(row.Id, sportIds, currentSports.Where(link => link.CourtId == row.Id).ToList());
            }
        }

        return courtIds;
    }

    private void ReplaceSports(Guid courtId, IReadOnlyList<Guid> sportIds, List<CourtSportRow> current)
    {
        if (sportIds.Any(id => id == Guid.Empty) || sportIds.Distinct().Count() != sportIds.Count)
            throw StoreRefusals.Refused("duplicate or null sport id");

        context.CourtSports.RemoveRange(current.Where(link => !sportIds.Contains(link.SportId)));
        context.CourtSports.AddRange(sportIds
            .Where(id => current.TrueForAll(link => link.SportId != id))
            .Select(id => new CourtSportRow { CourtId = courtId, SportId = id }));
    }

    private async Task DeleteCourtsAsync(
        Guid complexId,
        Guid[] deleteIds,
        CancellationToken cancellationToken)
    {
        var deletable = await context.Courts
            .Where(c => deleteIds.Contains(c.Id) && c.ComplexId == complexId)
            .ToListAsync(cancellationToken);
        if (deletable.Count != deleteIds.Length)
            throw StoreRefusals.Refused("delete court does not belong to complex");

        context.Courts.RemoveRange(deletable);
    }

    private IQueryable<ComplexWithCourtCount> WithCourtCount(IQueryable<ComplexRow> complexes) =>
        complexes.AsNoTracking().Select(c => new ComplexWithCourtCount(
            c,
            context.Courts.Count(court => court.ComplexId == c.Id)));

    private static string? NormalizeOptional(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static Complex ToDomain(ComplexRow row, int courtCount) =>
        Complex.Reconstitute(
            new ComplexId(row.Id),
            new OrganizationId(row.OrganizationId),
            row.Name,
            row.Key,
            row.Address,
            row.Location,
            row.Description,
            row.SortOrder,
            row.Preponderance,
            row.LogoImagePath,
            row.CoverImagePath,
            row.LayoutDiagramPath,
            row.IsActive,
            row.CreatedAtUtc,
            row.UpdatedAtUtc,
            courtCount);

    private static ComplexRow ToRow(Complex complex) => new()
    {
        Id = complex.Id.Value,
        OrganizationId = complex.OrganizationId.Value,
        Name = complex.Name,
        Key = complex.Key,
        Address = complex.Address,
        Location = complex.Location,
        Description = complex.Description,
        SortOrder = complex.SortOrder,
        Preponderance = complex.Preponderance,
        LogoImagePath = complex.LogoImagePath,
        CoverImagePath = complex.CoverImagePath,
        LayoutDiagramPath = complex.LayoutDiagramPath,
        IsActive = complex.IsActive,
        CreatedAtUtc = complex.CreatedAtUtc,
        UpdatedAtUtc = complex.UpdatedAtUtc,
    };

    private sealed record ComplexWithCourtCount(ComplexRow Complex, int CourtCount);
}
