namespace ZonarHub.Infrastructure.Persistence.Relational.Rows;

/// <summary>
/// Row of <c>team_members</c>: a player of a team, at its position in the team's order.
/// </summary>
public sealed class TeamMemberRow
{
    public Guid TeamId { get; set; }

    public Guid PlayerId { get; set; }

    /// <summary>1-based place of the member in the team's order.</summary>
    public int Position { get; set; }
}
