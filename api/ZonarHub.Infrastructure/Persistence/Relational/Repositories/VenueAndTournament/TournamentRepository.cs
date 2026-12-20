using Microsoft.EntityFrameworkCore;
using ZonarHub.Application.Abstractions;
using ZonarHub.Domain.Complexes;
using ZonarHub.Domain.Organizations;
using ZonarHub.Domain.Sports;
using ZonarHub.Domain.Tournaments;
using ZonarHub.Infrastructure.Persistence.Relational.Rows;

namespace ZonarHub.Infrastructure.Persistence.Relational.Repositories.VenueAndTournament;

/// <summary>
/// EF Core store of the canonical <see cref="Tournament"/>. <see cref="AddAsync"/> is tracked and committed by the
/// unit of work; it writes only the canonical columns, leaving the admin-only ones at their empty values.
/// </summary>
internal sealed class TournamentRepository(ZonarHubDbContext context) : ITournamentRepository
{
    public async Task<Tournament?> GetByIdAsync(TournamentId id, CancellationToken cancellationToken = default)
    {
        var row = await context.Tournaments.AsNoTracking()
            .FirstOrDefaultAsync(t => t.Id == id.Value, cancellationToken);

        return row is null ? null : ToDomain(row);
    }

    public async Task<IReadOnlyList<Tournament>> ListByOrganizationAsync(
        OrganizationId organizationId,
        CancellationToken cancellationToken = default)
    {
        var rows = await context.Tournaments.AsNoTracking()
            .Where(t => t.OrganizationId == organizationId.Value)
            .OrderByDescending(t => t.StartDate)
            .ToListAsync(cancellationToken);

        return rows.Select(ToDomain).ToList();
    }

    public Task AddAsync(Tournament tournament, CancellationToken cancellationToken = default)
    {
        context.Tournaments.Add(new TournamentRow
        {
            Id = tournament.Id.Value,
            OrganizationId = tournament.OrganizationId.Value,
            ComplexId = tournament.ComplexId?.Value,
            SportId = tournament.SportId.Value,
            Name = tournament.Name,
            Key = tournament.Key,
            StartDate = tournament.StartDate,
            EndDate = tournament.EndDate,
            RegistrationStartDate = tournament.RegistrationStartDate,
            RegistrationEndDate = tournament.RegistrationEndDate,
            Status = ToStatusStorage(tournament.Status),
            IsActive = tournament.IsActive,
            CreatedAtUtc = tournament.CreatedAtUtc,
            UpdatedAtUtc = tournament.UpdatedAtUtc,
        });

        return Task.CompletedTask;
    }

    private static Tournament ToDomain(TournamentRow row) =>
        Tournament.Reconstitute(
            new TournamentId(row.Id),
            new OrganizationId(row.OrganizationId),
            row.ComplexId is { } complexId ? new ComplexId(complexId) : null,
            new SportId(row.SportId),
            row.Name,
            row.Key,
            row.StartDate,
            row.EndDate,
            row.RegistrationStartDate,
            row.RegistrationEndDate,
            ParseStatus(row.Status),
            row.IsActive,
            row.CreatedAtUtc,
            row.UpdatedAtUtc);

    /// <summary>Unknown statuses, and a tournament without status, read as upcoming.</summary>
    private static TournamentStatus ParseStatus(string? value) => value?.ToLowerInvariant() switch
    {
        "active" => TournamentStatus.Active,
        "finished" => TournamentStatus.Finished,
        "cancelled" => TournamentStatus.Cancelled,
        _ => TournamentStatus.Upcoming,
    };

    private static string ToStatusStorage(TournamentStatus status) => status switch
    {
        TournamentStatus.Active => "active",
        TournamentStatus.Finished => "finished",
        TournamentStatus.Cancelled => "cancelled",
        _ => "upcoming",
    };
}
