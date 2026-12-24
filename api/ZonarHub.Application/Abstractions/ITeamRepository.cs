using ZonarHub.Application.Common.Pagination;
using ZonarHub.Domain.Organizations;
using ZonarHub.Domain.Sports;
using ZonarHub.Domain.Teams;

namespace ZonarHub.Application.Abstractions;

/// <summary>
/// Store of the organization-scoped teams and their members (S1 of teams). Every read and write is limited to one
/// organization; a team of another organization is reported as missing. Writes are immediate (no unit of work); a save
/// writes the team and all its members atomically.
/// </summary>
public interface ITeamRepository
{
    /// <summary>The organization's team with its members in order, or null.</summary>
    Task<Team?> GetByIdAsync(OrganizationId organizationId, TeamId id, CancellationToken cancellationToken = default);

    /// <summary>One page of the organization's teams ordered by name and id.</summary>
    Task<PageResult<Team>> SearchAsync(TeamSearch search, CancellationToken cancellationToken = default);

    /// <summary>
    /// Up to <paramref name="limit"/> of the organization's active, approved (<see cref="TeamStatus.Active"/>) teams of the
    /// sport whose name contains <paramref name="text"/>, ignoring case and accents (<see cref="Common.Text.TextFolding.Fold"/>),
    /// ordered by name and id.
    /// </summary>
    Task<IReadOnlyList<Team>> SearchApprovedAsync(
        OrganizationId organizationId,
        SportId sportId,
        string text,
        int limit,
        CancellationToken cancellationToken = default);

    /// <summary>The organization's team of the sport with this name (compared with <see cref="Team.NormalizeName"/>), or null.</summary>
    Task<Team?> FindByNameAsync(OrganizationId organizationId, SportId sportId, string name, CancellationToken cancellationToken = default);

    /// <summary>Inserts the team with its members.</summary>
    /// <exception cref="PersistenceConflictException">
    /// <see cref="TeamErrors.NameTaken"/> when another team of the organization and sport has the name (any case).
    /// </exception>
    Task AddAsync(Team team, CancellationToken cancellationToken = default);

    /// <summary>
    /// Writes every editable column of the organization's team and replaces its members; its status and pending time are not
    /// editable here.
    /// </summary>
    /// <exception cref="PersistenceConflictException">
    /// <see cref="TeamErrors.NameTaken"/>, or <see cref="TeamErrors.NotFound"/> when no team of the organization has this id.
    /// </exception>
    Task UpdateAsync(Team team, CancellationToken cancellationToken = default);

    /// <summary>Writes the <see cref="Team.Status"/>, <see cref="Team.PendingSinceUtc"/> and update time of the organization's team, nothing else.</summary>
    /// <exception cref="PersistenceConflictException"><see cref="TeamErrors.NotFound"/> when no team of the organization has this id.</exception>
    Task SetStatusAsync(Team team, CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes the organization's team with its members; false when there was none. Its rejected and cancelled registrations
    /// keep their participants and lose the team reference.
    /// </summary>
    /// <exception cref="PersistenceConflictException">
    /// <see cref="TeamErrors.InUse"/> while a pending, confirmed or waitlisted registration references the team.
    /// </exception>
    Task<bool> DeleteAsync(OrganizationId organizationId, TeamId id, CancellationToken cancellationToken = default);
}

/// <summary>Filter and page of <see cref="ITeamRepository.SearchAsync"/>.</summary>
/// <param name="SportId">Only teams of this sport; null for any.</param>
/// <param name="Text">Matches the name (contains, case-insensitive); blank matches all.</param>
/// <param name="Page">1-based page.</param>
/// <param name="Statuses">Only teams in these statuses; null for any.</param>
public sealed record TeamSearch(
    OrganizationId OrganizationId,
    SportId? SportId,
    string? Text,
    int Page,
    int PageSize,
    IReadOnlyCollection<TeamStatus>? Statuses = null);
