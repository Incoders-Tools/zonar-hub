using ZonarHub.Domain.Common;

namespace ZonarHub.Domain.Teams;

/// <summary>
/// Team errors. <see cref="NameTaken"/> and <see cref="InUse"/> come from the store (unique name per organization and sport;
/// a pending, confirmed or waitlisted registration still references the team).
/// </summary>
public static class TeamErrors
{
    public static readonly Error NotFound = Error.NotFound("teams.not_found", "teams.errors.not_found");
    public static readonly Error OrganizationIdRequired = Error.Validation("teams.organization_id_required", "teams.errors.organization_id_required");
    public static readonly Error SportRequired = Error.Validation("teams.sport_required", "teams.errors.sport_required");
    public static readonly Error NameRequired = Error.Validation("teams.name_required", "teams.errors.name_required");
    public static readonly Error NameTooLong = Error.Validation("teams.name_too_long", "teams.errors.name_too_long");

    /// <summary>The logo URL or the notes are longer than allowed.</summary>
    public static readonly Error FieldTooLong = Error.Validation("teams.field_too_long", "teams.errors.field_too_long");

    /// <summary>More than <see cref="Team.MaxMembers"/> members.</summary>
    public static readonly Error TooManyMembers = Error.Validation("teams.too_many_members", "teams.errors.too_many_members");

    /// <summary>A member that is not a player of the organization, a rejected player, an empty id or a repeated one.</summary>
    public static readonly Error InvalidMember = Error.Validation("teams.invalid_member", "teams.errors.invalid_member");

    /// <summary>The captain is not one of the members.</summary>
    public static readonly Error InvalidCaptain = Error.Validation("teams.invalid_captain", "teams.errors.invalid_captain");

    /// <summary>The sport is not enabled for the organization.</summary>
    public static readonly Error SportNotEnabled = Error.Validation("teams.sport_not_enabled", "teams.errors.sport_not_enabled");

    /// <summary>The category is not in the <c>categories</c> catalog.</summary>
    public static readonly Error UnknownCategory = Error.Validation("teams.unknown_category", "teams.errors.unknown_category");

    /// <summary>A team status filter outside <c>active</c>, <c>pending_approval</c> and <c>rejected</c>.</summary>
    public static readonly Error InvalidStatus = Error.Validation("teams.invalid_status", "teams.errors.invalid_status");

    /// <summary>The team's status does not allow the change (an approved team cannot be rejected).</summary>
    public static readonly Error InvalidStatusTransition = Error.Conflict("teams.invalid_status_transition", "teams.errors.invalid_status_transition");

    public static readonly Error NameTaken = Error.Conflict("teams.name_taken", "teams.errors.name_taken");
    public static readonly Error InUse = Error.Conflict("teams.in_use", "teams.errors.in_use");
}
