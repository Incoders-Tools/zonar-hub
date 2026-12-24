namespace ZonarHub.Domain.Teams;

/// <summary>
/// Approval of a <see cref="Team"/> by the organizer. Independent of <see cref="Team.IsActive"/>, which retires a team.
/// </summary>
public enum TeamStatus
{
    /// <summary>Approved: created by the organizer, or approved.</summary>
    Active = 1,

    /// <summary>Created on the public registration form and waiting for the organizer's approval.</summary>
    PendingApproval = 2,

    /// <summary>Refused by the organizer; new registrations refuse it.</summary>
    Rejected = 3,
}
