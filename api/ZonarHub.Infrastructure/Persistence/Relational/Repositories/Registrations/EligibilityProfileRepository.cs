using Microsoft.EntityFrameworkCore;
using ZonarHub.Application.Abstractions;
using ZonarHub.Domain.Organizations;
using ZonarHub.Domain.Registrations;
using ZonarHub.Infrastructure.Persistence.Relational.Rows;

namespace ZonarHub.Infrastructure.Persistence.Relational.Repositories.Registrations;

/// <summary>
/// EF Core store of eligibility profiles and their slots. A save writes the profile (insert, or replace within the same
/// organization) and replaces every slot in one transaction, as the former <c>save_tournament_eligibility_profile</c>
/// function did; <c>name_normalized</c> is the lowercase name behind the case-insensitive unique index. Store refusals
/// become <see cref="PersistenceConflictException"/> (<see cref="EligibilityProfileErrors.NotFound"/>,
/// <see cref="EligibilityProfileErrors.NameTaken"/>, <see cref="EligibilityProfileErrors.InUse"/>); other failures keep
/// their provider exception. The tournament's profile is one update of <c>tournaments.eligibility_profile_id</c> alone.
/// </summary>
internal sealed class EligibilityProfileRepository(ZonarHubDbContext context, IDatabaseErrorClassifier errors)
    : IEligibilityProfileRepository
{
    private const string NameIndex = "ux_tournament_eligibility_profiles_organization_name";
    private const string TournamentProfileKey = "fk_tournaments_eligibility_profile";

    public async Task<IReadOnlyList<EligibilityProfile>> ListByOrganizationAsync(
        OrganizationId organizationId,
        CancellationToken cancellationToken = default)
    {
        var rows = await context.EligibilityProfiles.AsNoTracking()
            .Where(p => p.OrganizationId == organizationId.Value)
            .OrderBy(p => p.Name)
            .ThenBy(p => p.Id)
            .ToListAsync(cancellationToken);
        return await WithSlotsAsync(rows, cancellationToken);
    }

    public async Task<EligibilityProfile?> GetByIdAsync(
        OrganizationId organizationId,
        EligibilityProfileId id,
        CancellationToken cancellationToken = default)
    {
        var rows = await context.EligibilityProfiles.AsNoTracking()
            .Where(p => p.OrganizationId == organizationId.Value && p.Id == id.Value)
            .ToListAsync(cancellationToken);
        return (await WithSlotsAsync(rows, cancellationToken)).SingleOrDefault();
    }

    public async Task<EligibilityProfileId?> GetTournamentProfileIdAsync(Guid tournamentId, CancellationToken cancellationToken = default)
    {
        var profileId = await context.Tournaments.AsNoTracking()
            .Where(t => t.Id == tournamentId)
            .Select(t => t.EligibilityProfileId)
            .FirstOrDefaultAsync(cancellationToken);
        return profileId is { } id ? new EligibilityProfileId(id) : null;
    }

    public async Task<bool> SetTournamentProfileIdAsync(
        Guid tournamentId,
        EligibilityProfileId? profileId,
        CancellationToken cancellationToken = default)
    {
        var value = profileId?.Value;
        try
        {
            var updated = await context.Tournaments
                .Where(t => t.Id == tournamentId)
                .ExecuteUpdateAsync(setters => setters.SetProperty(t => t.EligibilityProfileId, value), cancellationToken);
            return updated > 0;
        }
        catch (Exception exception) when (Violates(exception, DatabaseErrorKind.ForeignKeyViolation, TournamentProfileKey))
        {
            throw new PersistenceConflictException(EligibilityProfileErrors.NotFound);
        }
    }

    public async Task<EligibilityProfile> SaveAsync(EligibilityProfile profile, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(profile);

        var nowUtc = DateTime.SpecifyKind(profile.UpdatedAtUtc, DateTimeKind.Utc);
        try
        {
            await using (var transaction = await context.Database.BeginTransactionAsync(cancellationToken))
            {
                var row = await context.EligibilityProfiles.FirstOrDefaultAsync(p => p.Id == profile.Id.Value, cancellationToken);
                if (row is null)
                {
                    row = new EligibilityProfileRow
                    {
                        Id = profile.Id.Value,
                        OrganizationId = profile.OrganizationId.Value,
                        CreatedAtUtc = nowUtc,
                    };
                    context.EligibilityProfiles.Add(row);
                }
                else if (row.OrganizationId != profile.OrganizationId.Value)
                {
                    throw new PersistenceConflictException(EligibilityProfileErrors.NotFound);
                }

                row.Name = profile.Name;
                row.NameNormalized = profile.Name.ToLowerInvariant();
                row.Description = profile.Description;
                row.IsActive = profile.IsActive;
                row.UpdatedAtUtc = nowUtc;

                await context.EligibilityProfileSlots.Where(s => s.ProfileId == row.Id).ExecuteDeleteAsync(cancellationToken);
                context.EligibilityProfileSlots.AddRange(profile.Slots.Select(s => new EligibilityProfileSlotRow
                {
                    ProfileId = row.Id,
                    SlotNumber = s.SlotNumber,
                    GenderId = s.GenderId,
                    CategoryId = s.CategoryId,
                    MinAge = s.MinAge,
                    MaxAge = s.MaxAge,
                    Label = s.Label,
                    Required = s.Required,
                }));

                await context.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
            }
        }
        catch (DbUpdateException exception) when (Violates(exception, DatabaseErrorKind.UniqueViolation, NameIndex))
        {
            throw new PersistenceConflictException(EligibilityProfileErrors.NameTaken);
        }
        finally
        {
            context.DetachAll<EligibilityProfileRow>();
            context.DetachAll<EligibilityProfileSlotRow>();
        }

        return (await GetByIdAsync(profile.OrganizationId, profile.Id, cancellationToken))!;
    }

    public async Task<bool> DeleteAsync(OrganizationId organizationId, EligibilityProfileId id, CancellationToken cancellationToken = default)
    {
        try
        {
            var deleted = await context.EligibilityProfiles
                .Where(p => p.Id == id.Value && p.OrganizationId == organizationId.Value)
                .ExecuteDeleteAsync(cancellationToken);
            return deleted > 0;
        }
        catch (Exception exception) when (Violates(exception, DatabaseErrorKind.ForeignKeyViolation, TournamentProfileKey))
        {
            throw new PersistenceConflictException(EligibilityProfileErrors.InUse);
        }
    }

    private bool Violates(Exception exception, DatabaseErrorKind kind, string constraint) =>
        errors.Classify(exception) is var error && error.Kind == kind && error.ConstraintName == constraint;

    private async Task<IReadOnlyList<EligibilityProfile>> WithSlotsAsync(
        List<EligibilityProfileRow> rows,
        CancellationToken cancellationToken)
    {
        if (rows.Count == 0)
            return [];

        var ids = rows.Select(r => r.Id).ToList();
        var slots = (await context.EligibilityProfileSlots.AsNoTracking()
                .Where(s => ids.Contains(s.ProfileId))
                .ToListAsync(cancellationToken))
            .ToLookup(s => s.ProfileId);

        return rows.Select(row => EligibilityProfile.Reconstitute(
                new EligibilityProfileId(row.Id),
                new OrganizationId(row.OrganizationId),
                row.Name,
                row.Description,
                row.IsActive,
                slots[row.Id].Select(s => new EligibilitySlot(s.SlotNumber, s.GenderId, s.CategoryId, s.MinAge, s.MaxAge, s.Label, s.Required)).ToList(),
                DateTime.SpecifyKind(row.CreatedAtUtc, DateTimeKind.Utc),
                DateTime.SpecifyKind(row.UpdatedAtUtc, DateTimeKind.Utc)))
            .ToList();
    }
}
