using Microsoft.EntityFrameworkCore;
using ZonarHub.Application.Abstractions;
using ZonarHub.Infrastructure.Persistence.Relational.Rows;

namespace ZonarHub.Infrastructure.Persistence.Relational.Repositories.VenueAndTournament;

/// <summary>
/// EF Core store of the flat admin tournament. Every write is immediate and returns the stored row. A save that
/// hits <c>ux_tournaments_public_slug</c> raises <see cref="TournamentPublicSlugConflictException"/>; any other
/// unique or foreign key violation raises a <see cref="PersistenceConflictException"/> with
/// <see cref="PersistenceErrors.Conflict"/>.
/// </summary>
internal sealed class TournamentAdminRepository(
    ZonarHubDbContext context,
    IDatabaseErrorClassifier classifier) : ITournamentAdminRepository
{
    private const string PublicSlugIndex = "ux_tournaments_public_slug";

    public async Task<IReadOnlyList<TournamentAdminDto>> ListByOrganizationAsync(
        Guid organizationId,
        CancellationToken cancellationToken = default)
    {
        var rows = await context.Tournaments.AsNoTracking()
            .Where(t => t.OrganizationId == organizationId)
            .OrderByDescending(t => t.StartDate)
            .ToListAsync(cancellationToken);

        return rows.Select(ToDto).ToList();
    }

    public async Task<TournamentAdminDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var row = await FindAsync(id, cancellationToken);
        return row is null ? null : ToDto(row);
    }

    public async Task<TournamentAdminDto> AddAsync(
        TournamentAdminDto tournament,
        CancellationToken cancellationToken = default)
    {
        var row = ToRow(tournament);
        context.Tournaments.Add(row);
        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (IsPublicSlugConflict(exception, tournament))
        {
            throw new TournamentPublicSlugConflictException(tournament.PublicSlug!);
        }
        catch (DbUpdateException exception)
            when (StoreRefusals.Conflict(classifier, exception, PersistenceErrors.Conflict) is { } conflict)
        {
            throw conflict;
        }
        finally
        {
            // A refused row must not be retried by a later save, and a stored one is read back below.
            context.Entry(row).State = EntityState.Detached;
        }

        return await ReadBackAsync(row, cancellationToken);
    }

    /// <summary>
    /// Overwrites every column of the tournament with this id except the registration closing, which only
    /// <see cref="SetRegistrationsClosedAsync"/> writes (an edit read before a close must not reopen it). When no
    /// tournament has the id nothing is written and the given values are returned.
    /// </summary>
    public async Task<TournamentAdminDto> UpdateAsync(
        TournamentAdminDto tournament,
        CancellationToken cancellationToken = default)
    {
        var row = ToRow(tournament);
        try
        {
            await context.Tournaments
                .Where(t => t.Id == row.Id)
                .ExecuteUpdateAsync(
                    setters => setters
                        .SetProperty(t => t.OrganizationId, row.OrganizationId)
                        .SetProperty(t => t.Name, row.Name)
                        .SetProperty(t => t.Key, row.Key)
                        .SetProperty(t => t.ComplexId, row.ComplexId)
                        .SetProperty(t => t.SportId, row.SportId)
                        .SetProperty(t => t.CategoryId, row.CategoryId)
                        .SetProperty(t => t.GenderId, row.GenderId)
                        .SetProperty(t => t.ModalityId, row.ModalityId)
                        .SetProperty(t => t.TournamentTypeId, row.TournamentTypeId)
                        .SetProperty(t => t.RuleSetId, row.RuleSetId)
                        .SetProperty(t => t.Status, row.Status)
                        .SetProperty(t => t.StartDate, row.StartDate)
                        .SetProperty(t => t.EndDate, row.EndDate)
                        .SetProperty(t => t.RegistrationStartDate, row.RegistrationStartDate)
                        .SetProperty(t => t.RegistrationEndDate, row.RegistrationEndDate)
                        .SetProperty(t => t.MaxPairs, row.MaxPairs)
                        .SetProperty(t => t.Description, row.Description)
                        .SetProperty(t => t.Rules, row.Rules)
                        .SetProperty(t => t.ImageUrl, row.ImageUrl)
                        .SetProperty(t => t.CoverImageUrl, row.CoverImageUrl)
                        .SetProperty(t => t.RegistrationFeePerPair, row.RegistrationFeePerPair)
                        .SetProperty(t => t.PrizeMoney, row.PrizeMoney)
                        .SetProperty(t => t.PointsToAward, row.PointsToAward)
                        .SetProperty(t => t.SumValue, row.SumValue)
                        .SetProperty(t => t.Observations, row.Observations)
                        .SetProperty(t => t.IsActive, row.IsActive)
                        .SetProperty(t => t.SelectedCourtIds, row.SelectedCourtIds)
                        .SetProperty(t => t.CreatedAtUtc, row.CreatedAtUtc)
                        .SetProperty(t => t.UpdatedAtUtc, row.UpdatedAtUtc)
                        .SetProperty(t => t.IsPublic, row.IsPublic)
                        .SetProperty(t => t.PublicSlug, row.PublicSlug)
                        .SetProperty(t => t.CategoryTolerance, row.CategoryTolerance)
                        .SetProperty(t => t.TeamMinMembers, row.TeamMinMembers)
                        .SetProperty(t => t.TeamMaxMembers, row.TeamMaxMembers)
                        .SetProperty(t => t.MatchDurationMinutes, row.MatchDurationMinutes),
                    cancellationToken);
        }
        catch (Exception exception) when (IsPublicSlugConflict(exception, tournament))
        {
            throw new TournamentPublicSlugConflictException(tournament.PublicSlug!);
        }
        catch (Exception exception)
            when (StoreRefusals.Conflict(classifier, exception, PersistenceErrors.Conflict) is { } conflict)
        {
            throw conflict;
        }

        return await ReadBackAsync(row, cancellationToken);
    }

    /// <summary>One conditional update: a tournament already in the requested state is not matched, so it keeps its close time.</summary>
    public Task SetRegistrationsClosedAsync(Guid id, bool closed, DateTime nowUtc, CancellationToken cancellationToken = default)
    {
        DateTime? closedAtUtc = closed ? nowUtc : null;
        return context.Tournaments
            .Where(t => t.Id == id && t.RegistrationsClosed != closed)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(t => t.RegistrationsClosed, closed)
                    .SetProperty(t => t.RegistrationsClosedAtUtc, closedAtUtc)
                    .SetProperty(t => t.UpdatedAtUtc, nowUtc),
                cancellationToken);
    }

    public Task DeleteAsync(Guid id, CancellationToken cancellationToken = default) =>
        context.Tournaments.Where(t => t.Id == id).ExecuteDeleteAsync(cancellationToken);

    /// <summary>The row as stored (the store rounds decimals), or the written values when no row has its id.</summary>
    private async Task<TournamentAdminDto> ReadBackAsync(TournamentRow written, CancellationToken cancellationToken) =>
        ToDto(await FindAsync(written.Id, cancellationToken) ?? written);

    private Task<TournamentRow?> FindAsync(Guid id, CancellationToken cancellationToken) =>
        context.Tournaments.AsNoTracking().FirstOrDefaultAsync(t => t.Id == id, cancellationToken);

    /// <summary>Only a violation of the public slug index, on a save that sets a slug, is a slug conflict.</summary>
    private bool IsPublicSlugConflict(Exception exception, TournamentAdminDto tournament) =>
        tournament.PublicSlug is not null &&
        classifier.Classify(exception) is { Kind: DatabaseErrorKind.UniqueViolation, ConstraintName: PublicSlugIndex };

    private static TournamentAdminDto ToDto(TournamentRow row) => new(
        row.Id,
        row.OrganizationId,
        row.Name,
        row.Key,
        row.ComplexId,
        row.SportId,
        row.CategoryId,
        row.GenderId,
        row.ModalityId,
        row.TournamentTypeId,
        row.RuleSetId,
        row.Status,
        row.StartDate,
        row.EndDate,
        row.RegistrationStartDate,
        row.RegistrationEndDate,
        row.MaxPairs,
        row.Description,
        row.Rules,
        row.ImageUrl,
        row.CoverImageUrl,
        row.RegistrationFeePerPair,
        row.PrizeMoney,
        row.PointsToAward,
        row.SumValue,
        row.Observations,
        row.IsActive,
        row.SelectedCourtIds,
        row.CreatedAtUtc,
        row.UpdatedAtUtc,
        row.IsPublic,
        row.PublicSlug,
        row.RegistrationsClosed,
        row.RegistrationsClosedAtUtc,
        row.CategoryTolerance,
        row.TeamMinMembers,
        row.TeamMaxMembers,
        row.MatchDurationMinutes);

    private static TournamentRow ToRow(TournamentAdminDto dto) => new()
    {
        Id = dto.Id,
        OrganizationId = dto.OrganizationId,
        Name = dto.Name,
        Key = dto.Key,
        ComplexId = dto.ComplexId,
        SportId = dto.SportId,
        CategoryId = dto.CategoryId,
        GenderId = dto.GenderId,
        ModalityId = dto.ModalityId,
        TournamentTypeId = dto.TournamentTypeId,
        RuleSetId = dto.RuleSetId,
        Status = dto.Status,
        StartDate = dto.StartDate,
        EndDate = dto.EndDate,
        RegistrationStartDate = dto.RegistrationStartDate,
        RegistrationEndDate = dto.RegistrationEndDate,
        MaxPairs = dto.MaxPairs,
        Description = dto.Description,
        Rules = dto.Rules,
        ImageUrl = dto.ImageUrl,
        CoverImageUrl = dto.CoverImageUrl,
        RegistrationFeePerPair = dto.RegistrationFeePerPair,
        PrizeMoney = dto.PrizeMoney,
        PointsToAward = dto.PointsToAward,
        SumValue = dto.SumValue,
        Observations = dto.Observations,
        IsActive = dto.IsActive,
        SelectedCourtIds = dto.SelectedCourtIds.ToList(),
        CreatedAtUtc = dto.CreatedAtUtc,
        UpdatedAtUtc = dto.UpdatedAtUtc,
        IsPublic = dto.IsPublic,
        PublicSlug = dto.PublicSlug,
        RegistrationsClosed = dto.RegistrationsClosed,
        RegistrationsClosedAtUtc = dto.RegistrationsClosedAtUtc,
        CategoryTolerance = dto.CategoryTolerance,
        TeamMinMembers = dto.TeamMinMembers,
        TeamMaxMembers = dto.TeamMaxMembers,
        MatchDurationMinutes = dto.MatchDurationMinutes,
    };
}
