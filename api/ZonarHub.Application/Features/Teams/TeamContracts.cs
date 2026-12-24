using ZonarHub.Domain.Players;
using ZonarHub.Domain.Sports;
using ZonarHub.Domain.Teams;

namespace ZonarHub.Application.Features.Teams;

/// <summary>
/// Body of <c>POST</c> and <c>PUT /api/admin/organizations/{organizationId}/teams</c> (S1 of teams). Text is trimmed; blank
/// optional values are stored as null.
/// </summary>
/// <param name="Name">Required, up to 120 characters; unique per organization and sport ignoring case.</param>
/// <param name="SportId">A sport enabled for the organization.</param>
/// <param name="CategoryId">Optional id of the <c>categories</c> catalog.</param>
/// <param name="LogoUrl">Optional, up to 500 characters.</param>
/// <param name="Notes">Optional, up to 2000 characters.</param>
/// <param name="MemberPlayerIds">The members in order: players of the organization that are not rejected, each once, at most 50.</param>
/// <param name="CaptainPlayerId">Optional; one of <paramref name="MemberPlayerIds"/>.</param>
/// <param name="IsActive">Only read on update: false retires the team (new registrations refuse it).</param>
public sealed record TeamBody(
    string? Name,
    Guid SportId,
    Guid? CategoryId = null,
    string? LogoUrl = null,
    string? Notes = null,
    IReadOnlyList<Guid>? MemberPlayerIds = null,
    Guid? CaptainPlayerId = null,
    bool IsActive = true);

/// <summary>A team of the organization. Timestamps are UTC.</summary>
/// <param name="Status">
/// <c>active</c> (approved), <c>pending_approval</c> (created on the public registration form, waiting for the organizer) or
/// <c>rejected</c>; see <see cref="TeamApiNames"/>.
/// </param>
/// <param name="PendingSince">When the team started waiting for approval; null unless <c>pending_approval</c>.</param>
/// <param name="Members">The members in their order.</param>
public sealed record TeamResponse(
    Guid Id,
    Guid OrganizationId,
    Guid SportId,
    string Name,
    Guid? CategoryId,
    string? LogoUrl,
    string? Notes,
    bool IsActive,
    string Status,
    DateTime? PendingSince,
    Guid? CaptainPlayerId,
    IReadOnlyList<TeamMemberResponse> Members,
    DateTime CreatedAt,
    DateTime UpdatedAt);

/// <summary>A member of a team.</summary>
/// <param name="DisplayName">The player's first and last name separated by a space.</param>
public sealed record TeamMemberResponse(Guid PlayerId, string DisplayName, bool IsCaptain);

/// <summary>The API spelling of <see cref="TeamStatus"/>; parsing is exact (ordinal, case-sensitive).</summary>
public static class TeamApiNames
{
    private static readonly Dictionary<TeamStatus, string> Statuses = new()
    {
        [TeamStatus.Active] = "active",
        [TeamStatus.PendingApproval] = "pending_approval",
        [TeamStatus.Rejected] = "rejected",
    };

    public static string Name(TeamStatus value) => Statuses[value];

    public static bool TryParse(string? name, out TeamStatus value)
    {
        foreach (var (candidate, wire) in Statuses)
        {
            if (string.Equals(wire, name, StringComparison.Ordinal))
            {
                value = candidate;
                return true;
            }
        }

        value = default;
        return false;
    }
}

internal static class TeamMapper
{
    /// <summary>
    /// The team with its members' names from <paramref name="players"/>; a member the store no longer has keeps its id with an
    /// empty name.
    /// </summary>
    public static TeamResponse ToResponse(Team team, IReadOnlyDictionary<PlayerId, Player> players) => new(
        team.Id.Value,
        team.OrganizationId.Value,
        team.SportId.Value,
        team.Name,
        team.CategoryId,
        team.LogoUrl,
        team.Notes,
        team.IsActive,
        TeamApiNames.Name(team.Status),
        team.PendingSinceUtc,
        team.CaptainPlayerId?.Value,
        team.Members
            .Select(id => new TeamMemberResponse(id.Value, players.GetValueOrDefault(id)?.DisplayName ?? string.Empty, id == team.CaptainPlayerId))
            .ToList(),
        team.CreatedAtUtc,
        team.UpdatedAtUtc);

    public static TeamDetails ToDetails(TeamBody body) => new(
        body.Name!,
        new SportId(body.SportId),
        body.CategoryId,
        body.LogoUrl,
        body.Notes,
        (body.MemberPlayerIds ?? []).Select(id => new PlayerId(id)).ToList(),
        body.CaptainPlayerId is { } captain ? new PlayerId(captain) : null);
}
