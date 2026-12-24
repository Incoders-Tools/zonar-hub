namespace ZonarHub.Domain.Players;

/// <summary>
/// Approval of a <see cref="Player"/> by the organizer. Independent of <see cref="Player.IsActive"/>, which retires a player.
/// </summary>
public enum PlayerStatus
{
    /// <summary>Approved: created by the organizer, approved, or stored before approvals existed.</summary>
    Active = 1,

    /// <summary>Typed on the public registration form and waiting for the organizer's approval.</summary>
    PendingApproval = 2,

    /// <summary>Refused by the organizer; new registrations refuse it.</summary>
    Rejected = 3,
}
