using ZonarHub.Domain.Common;

namespace ZonarHub.Application.Features.AdminTournaments;

public static class AdminTournamentErrors
{
    public static readonly Error Forbidden = Error.Failure(
        "tournaments.forbidden",
        "tournaments.errors.forbidden");

    public static readonly Error NotFound = Error.NotFound(
        "tournaments.not_found",
        "tournaments.errors.not_found");

    public static readonly Error OrganizationRequired = Error.Validation(
        "tournaments.organization_required",
        "tournaments.errors.organization_required");

    public static readonly Error NameRequired = Error.Validation(
        "tournaments.name_required",
        "tournaments.errors.name_required");

    public static readonly Error SportRequired = Error.Validation(
        "tournaments.sport_required",
        "tournaments.errors.sport_required");

    public static readonly Error InvalidDateRange = Error.Validation(
        "tournaments.invalid_date_range",
        "tournaments.errors.invalid_date_range");

    /// <summary>A category tolerance outside 0 to <see cref="ZonarHub.Domain.Registrations.RegistrationEligibility.MaxCategoryTolerance"/>.</summary>
    public static readonly Error InvalidCategoryTolerance = Error.Validation(
        "tournaments.invalid_category_tolerance",
        "tournaments.errors.invalid_category_tolerance");

    /// <summary>
    /// A teams tournament's <c>teamMinMembers</c> or <c>teamMaxMembers</c> outside 1 to
    /// <see cref="ZonarHub.Domain.Teams.Team.MaxMembers"/>, or the minimum above the maximum.
    /// </summary>
    public static readonly Error InvalidTeamSize = Error.Validation(
        "tournaments.invalid_team_size",
        "tournaments.errors.invalid_team_size");

    /// <summary>A match duration outside <see cref="ZonarHub.Domain.Scheduling.MatchDuration"/> (15 to 300 minutes).</summary>
    public static readonly Error InvalidMatchDuration = Error.Validation(
        "tournaments.invalid_match_duration",
        "tournaments.errors.invalid_match_duration");

    /// <summary>
    /// Creating, moving or un-cancelling the tournament would put a calendar month of its dates at the organization
    /// plan's monthly tournament limit (<see cref="ZonarHub.Domain.Plans.PlanMonthLimit"/>).
    /// </summary>
    public static readonly Error PlanMonthLimit = Error.Conflict(
        "tournaments.plan_month_limit",
        "tournaments.errors.plan_month_limit");

    /// <summary>The gender exists but does not apply to tournaments (the seeded <c>unspecified</c>).</summary>
    public static readonly Error GenderNotAllowed = Error.Validation(
        "tournaments.gender_not_allowed",
        "tournaments.errors.gender_not_allowed");
}
