using ZonarHub.Domain.Players;

namespace ZonarHub.Infrastructure.Persistence.Relational.Repositories.Registrations;

/// <summary>Stored spellings of <see cref="PlayerStatus"/> in <c>players.status</c>; a stored value outside them is rejected on read.</summary>
internal static class PlayerWireNames
{
    private static readonly IReadOnlyDictionary<PlayerStatus, string> Statuses = new Dictionary<PlayerStatus, string>
    {
        [PlayerStatus.Active] = "active",
        [PlayerStatus.PendingApproval] = "pending_approval",
        [PlayerStatus.Rejected] = "rejected",
    };

    public static string ToWireName(this PlayerStatus value) => Statuses[value];

    public static PlayerStatus Parse(string value) =>
        Statuses.FirstOrDefault(pair => string.Equals(pair.Value, value, StringComparison.Ordinal)) is { Value: not null } match
            ? match.Key
            : throw new InvalidOperationException($"Unknown stored player status '{value}'.");
}
