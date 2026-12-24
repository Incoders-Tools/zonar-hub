using Microsoft.EntityFrameworkCore;
using ZonarHub.Application.Abstractions;
using ZonarHub.Application.Common.Pagination;
using ZonarHub.Application.Common.Text;
using ZonarHub.Domain.Organizations;
using ZonarHub.Domain.Players;
using ZonarHub.Domain.Sports;
using ZonarHub.Domain.Teams;
using ZonarHub.Infrastructure.Persistence.Relational.Rows;

namespace ZonarHub.Infrastructure.Persistence.Relational.Repositories.Registrations;

/// <summary>
/// EF Core store of teams and their members. Every query carries the organization filter. A save writes the team (insert,
/// or update within the same organization) and replaces every member in one transaction; <c>name_normalized</c>
/// (<see cref="Team.NormalizeName"/>) is behind the case-insensitive unique index per organization and sport. Store refusals
/// become <see cref="PersistenceConflictException"/> (<see cref="TeamErrors.NameTaken"/>, <see cref="TeamErrors.NotFound"/>,
/// <see cref="TeamErrors.InUse"/>); other failures keep their provider exception. Timestamps are written and read as UTC;
/// the status uses <see cref="TeamWireNames"/>.
/// </summary>
/// <remarks>
/// <see cref="SearchApprovedAsync"/> ignores accents, which portable SQL cannot do: the store narrows the rows to the
/// organization's active, approved teams of the sport and the accent- and case-insensitive match
/// (<see cref="TextFolding.Fold"/>) runs on those rows, as the player search does.
/// </remarks>
internal sealed class TeamRepository(ZonarHubDbContext context, IDatabaseErrorClassifier errors) : ITeamRepository
{
    private const string NameIndex = "ux_teams_organization_sport_name";

    public async Task<Team?> GetByIdAsync(OrganizationId organizationId, TeamId id, CancellationToken cancellationToken = default)
    {
        var rows = await Scoped(organizationId).Where(t => t.Id == id.Value).ToListAsync(cancellationToken);
        return (await WithMembersAsync(rows, cancellationToken)).SingleOrDefault();
    }

    public async Task<PageResult<Team>> SearchAsync(TeamSearch search, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(search);

        var paging = new PageRequest(search.Page, search.PageSize).Normalize();
        var query = Scoped(search.OrganizationId);
        if (search.SportId is { } sport)
            query = query.Where(t => t.SportId == sport.Value);

        if (!string.IsNullOrWhiteSpace(search.Text))
        {
            var needle = search.Text.Trim().ToLowerInvariant();
            query = query.Where(t => t.NameNormalized.Contains(needle));
        }

        if (search.Statuses is { } statuses)
        {
            var wires = statuses.Select(s => s.ToWireName()).ToList();
            query = query.Where(t => wires.Contains(t.Status));
        }

        var total = await query.CountAsync(cancellationToken);
        var rows = await query
            .OrderBy(t => t.Name)
            .ThenBy(t => t.Id)
            .Skip(paging.Skip)
            .Take(paging.PageSize)
            .ToListAsync(cancellationToken);
        return new PageResult<Team>(await WithMembersAsync(rows, cancellationToken), paging.Page, paging.PageSize, total);
    }

    public async Task<IReadOnlyList<Team>> SearchApprovedAsync(
        OrganizationId organizationId,
        SportId sportId,
        string text,
        int limit,
        CancellationToken cancellationToken = default)
    {
        if (TextFolding.Fold(text) is not { } needle)
            return [];

        var active = TeamStatus.Active.ToWireName();
        var candidates = await Scoped(organizationId)
            .Where(t => t.SportId == sportId.Value && t.IsActive && t.Status == active)
            .ToListAsync(cancellationToken);
        var found = candidates
            .Where(t => TextFolding.Fold(t.Name)?.Contains(needle, StringComparison.Ordinal) == true)
            .OrderBy(t => t.Name, StringComparer.Ordinal)
            .ThenBy(t => t.Id)
            .Take(limit)
            .ToList();
        return await WithMembersAsync(found, cancellationToken);
    }

    public async Task<Team?> FindByNameAsync(OrganizationId organizationId, SportId sportId, string name, CancellationToken cancellationToken = default)
    {
        var normalized = Team.NormalizeName(name);
        var rows = await Scoped(organizationId)
            .Where(t => t.SportId == sportId.Value && t.NameNormalized == normalized)
            .ToListAsync(cancellationToken);
        return (await WithMembersAsync(rows, cancellationToken)).SingleOrDefault();
    }

    public Task AddAsync(Team team, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(team);

        return SaveAsync(team, insert: true, cancellationToken);
    }

    public Task UpdateAsync(Team team, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(team);

        return SaveAsync(team, insert: false, cancellationToken);
    }

    public async Task SetStatusAsync(Team team, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(team);

        var status = team.Status.ToWireName();
        DateTime? pendingSince = team.PendingSinceUtc is { } pending ? Utc(pending) : null;
        var updatedAt = Utc(team.UpdatedAtUtc);
        var updated = await context.Teams
            .Where(t => t.Id == team.Id.Value && t.OrganizationId == team.OrganizationId.Value)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(t => t.Status, status)
                    .SetProperty(t => t.PendingSinceUtc, pendingSince)
                    .SetProperty(t => t.UpdatedAtUtc, updatedAt),
                cancellationToken);
        if (updated == 0)
            throw new PersistenceConflictException(TeamErrors.NotFound);
    }

    /// <summary>
    /// One transaction: an active registration of the team refuses the delete; otherwise the team goes with its members and
    /// its other registrations lose the reference (<c>fk_tournament_registrations_team</c> sets it null).
    /// </summary>
    public async Task<bool> DeleteAsync(OrganizationId organizationId, TeamId id, CancellationToken cancellationToken = default)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, cancellationToken);
        if (!await Scoped(organizationId).AnyAsync(t => t.Id == id.Value, cancellationToken))
            return false;

        if (await context.TournamentRegistrations.AsNoTracking().AnyAsync(r => r.TeamId == id.Value && r.IsActive, cancellationToken))
            throw new PersistenceConflictException(TeamErrors.InUse);

        var deleted = await context.Teams
            .Where(t => t.Id == id.Value && t.OrganizationId == organizationId.Value)
            .ExecuteDeleteAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return deleted > 0;
    }

    private async Task SaveAsync(Team team, bool insert, CancellationToken cancellationToken)
    {
        try
        {
            await using (var transaction = await context.Database.BeginTransactionAsync(cancellationToken))
            {
                TeamRow? row;
                if (insert)
                {
                    row = new TeamRow
                    {
                        Id = team.Id.Value,
                        OrganizationId = team.OrganizationId.Value,
                        Status = team.Status.ToWireName(),
                        PendingSinceUtc = team.PendingSinceUtc is { } pending ? Utc(pending) : null,
                        CreatedAtUtc = Utc(team.CreatedAtUtc),
                    };
                    context.Teams.Add(row);
                }
                else
                {
                    row = await context.Teams.FirstOrDefaultAsync(
                        t => t.Id == team.Id.Value && t.OrganizationId == team.OrganizationId.Value, cancellationToken)
                        ?? throw new PersistenceConflictException(TeamErrors.NotFound);
                    await context.TeamMembers.Where(m => m.TeamId == row.Id).ExecuteDeleteAsync(cancellationToken);
                }

                row.SportId = team.SportId.Value;
                row.Name = team.Name;
                row.NameNormalized = Team.NormalizeName(team.Name);
                row.CategoryId = team.CategoryId;
                row.LogoUrl = team.LogoUrl;
                row.Notes = team.Notes;
                row.IsActive = team.IsActive;
                row.CaptainPlayerId = team.CaptainPlayerId?.Value;
                row.UpdatedAtUtc = Utc(team.UpdatedAtUtc);
                context.TeamMembers.AddRange(team.Members.Select((member, index) => new TeamMemberRow
                {
                    TeamId = row.Id,
                    PlayerId = member.Value,
                    Position = index + 1,
                }));

                await context.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
            }
        }
        catch (DbUpdateException exception) when (errors.Classify(exception) is { Kind: DatabaseErrorKind.UniqueViolation, ConstraintName: NameIndex })
        {
            throw new PersistenceConflictException(TeamErrors.NameTaken);
        }
        finally
        {
            context.DetachAll<TeamRow>();
            context.DetachAll<TeamMemberRow>();
        }
    }

    private IQueryable<TeamRow> Scoped(OrganizationId organizationId) =>
        context.Teams.AsNoTracking().Where(t => t.OrganizationId == organizationId.Value);

    /// <summary>The teams in their order, each with its members by position.</summary>
    private async Task<IReadOnlyList<Team>> WithMembersAsync(List<TeamRow> rows, CancellationToken cancellationToken)
    {
        if (rows.Count == 0)
            return [];

        var ids = rows.Select(r => r.Id).ToList();
        var members = (await context.TeamMembers.AsNoTracking()
                .Where(m => ids.Contains(m.TeamId))
                .ToListAsync(cancellationToken))
            .ToLookup(m => m.TeamId);

        return rows.Select(row => Team.Reconstitute(
                new TeamId(row.Id),
                new OrganizationId(row.OrganizationId),
                new TeamDetails(
                    row.Name,
                    new SportId(row.SportId),
                    row.CategoryId,
                    row.LogoUrl,
                    row.Notes,
                    members[row.Id].OrderBy(m => m.Position).Select(m => new PlayerId(m.PlayerId)).ToList(),
                    row.CaptainPlayerId is { } captain ? new PlayerId(captain) : null),
                row.IsActive,
                TeamWireNames.Parse(row.Status),
                row.PendingSinceUtc is { } pending ? Utc(pending) : null,
                Utc(row.CreatedAtUtc),
                Utc(row.UpdatedAtUtc)))
            .ToList();
    }

    private static DateTime Utc(DateTime value) => DateTime.SpecifyKind(value, DateTimeKind.Utc);
}
