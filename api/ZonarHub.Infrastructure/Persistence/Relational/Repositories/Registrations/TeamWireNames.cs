using ZonarHub.Domain.Teams;

namespace ZonarHub.Infrastructure.Persistence.Relational.Repositories.Registrations;

/// <summary>Stored spellings of <see cref="TeamStatus"/> in <c>teams.status</c>; a stored value outside them is rejected on read.</summary>
internal static class TeamWireNames
{
    private static readonly IReadOnlyDictionary<TeamStatus, string> Statuses = new Dictionary<TeamStatus, string>
    {
        [TeamStatus.Active] = "active",
        [TeamStatus.PendingApproval] = "pending_approval",
        [TeamStatus.Rejected] = "rejected",
    };

    public static string ToWireName(this TeamStatus value) => Statuses[value];

    public static TeamStatus Parse(string value) =>
        Statuses.FirstOrDefault(pair => string.Equals(pair.Value, value, StringComparison.Ordinal)) is { Value: not null } match
            ? match.Key
            : throw new InvalidOperationException($"Unknown stored team status '{value}'.");
}
