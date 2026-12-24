using ZonarHub.Application.Abstractions;
using ZonarHub.Domain.Common;
using ZonarHub.Domain.Players;
using ZonarHub.Domain.Teams;

namespace ZonarHub.Application.Features.Teams;

/// <summary>
/// The references of a team the store does not check by itself (S1 of teams): its sport is enabled for the organization,
/// its category exists and its members are players of the organization that are not rejected. Shared by create and update.
/// </summary>
internal sealed class TeamReferences(IPlayerRepository players, IOrganizationSportRepository sports, ICategoryRepository categories)
{
    /// <summary>
    /// The members' players by id, or the first failure: <see cref="TeamErrors.SportNotEnabled"/>,
    /// <see cref="TeamErrors.UnknownCategory"/>, <see cref="TeamErrors.InvalidMember"/>.
    /// </summary>
    public async Task<Result<IReadOnlyDictionary<PlayerId, Player>>> CheckAsync(Team team, CancellationToken cancellationToken)
    {
        var enabled = await sports.GetEnabledSportIdsAsync(team.OrganizationId, cancellationToken);
        if (!enabled.Contains(team.SportId))
            return Result.Failure<IReadOnlyDictionary<PlayerId, Player>>(TeamErrors.SportNotEnabled);

        if (team.CategoryId is { } category && (await categories.GetAllAsync(cancellationToken)).All(c => c.Id != category))
            return Result.Failure<IReadOnlyDictionary<PlayerId, Player>>(TeamErrors.UnknownCategory);

        var members = await MembersAsync(players, team, cancellationToken);
        return team.Members.All(id => members.TryGetValue(id, out var player) && player.Status != PlayerStatus.Rejected)
            ? Result.Success(members)
            : Result.Failure<IReadOnlyDictionary<PlayerId, Player>>(TeamErrors.InvalidMember);
    }

    /// <summary>The organization's players among the team's members, by id.</summary>
    public static async Task<IReadOnlyDictionary<PlayerId, Player>> MembersAsync(IPlayerRepository players, Team team, CancellationToken cancellationToken) =>
        team.Members.Count == 0
            ? new Dictionary<PlayerId, Player>()
            : (await players.GetByIdsAsync(team.OrganizationId, team.Members, cancellationToken)).ToDictionary(p => p.Id);

    /// <summary>The organization's players among the members of every team in <paramref name="teams"/>, by id (one read).</summary>
    public static async Task<IReadOnlyDictionary<PlayerId, Player>> MembersAsync(
        IPlayerRepository players,
        IReadOnlyList<Team> teams,
        CancellationToken cancellationToken)
    {
        var ids = teams.SelectMany(t => t.Members).Distinct().ToList();
        return teams.Count == 0 || ids.Count == 0
            ? new Dictionary<PlayerId, Player>()
            : (await players.GetByIdsAsync(teams[0].OrganizationId, ids, cancellationToken)).ToDictionary(p => p.Id);
    }
}
