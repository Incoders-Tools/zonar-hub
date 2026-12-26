using ZonarHub.Application.Abstractions;
using ZonarHub.Domain.Common;
using ZonarHub.Domain.Organizations;
using ZonarHub.Domain.Plans;

namespace ZonarHub.Application.Features.AdminTournaments;

/// <summary>
/// Enforces the organization plan's monthly tournament limit (<see cref="PlanMonthLimit"/>) on tournament create and
/// update. Only tournaments that occupy their months count: a <c>cancelled</c> status never does, on either side. System
/// administrators are exempt (the demo data seeding acts as one).
/// </summary>
internal sealed class TournamentPlanGuard
{
    private const string CancelledStatus = "cancelled";

    private readonly TournamentOrganizationAccess _access;
    private readonly IOrganizationRepository _organizations;
    private readonly ITournamentAdminRepository _tournaments;

    public TournamentPlanGuard(
        TournamentOrganizationAccess access,
        IOrganizationRepository organizations,
        ITournamentAdminRepository tournaments)
    {
        _access = access;
        _organizations = organizations;
        _tournaments = tournaments;
    }

    /// <summary>True for the <c>cancelled</c> status key (any case, surrounding spaces ignored).</summary>
    public static bool IsCancelled(string? status) =>
        string.Equals(status?.Trim(), CancelledStatus, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Whether an update must pass the guard: it keeps or makes the tournament non-cancelled and either changes its
    /// dates or un-cancels it. Any other update never changes the months the tournament occupies, so existing overlaps stay.
    /// </summary>
    public static bool AppliesToUpdate(TournamentAdminDto current, DateOnly startDate, DateOnly endDate, string? status) =>
        !IsCancelled(status) &&
        (current.StartDate != startDate || current.EndDate != endDate || IsCancelled(current.Status));

    /// <summary>
    /// Success when a non-cancelled tournament of the organization from <paramref name="startDate"/> to
    /// <paramref name="endDate"/> fits its plan next to the organization's other non-cancelled tournaments (the one with
    /// <paramref name="excludedTournamentId"/>, the tournament being updated, is not another one); otherwise
    /// <see cref="AdminTournamentErrors.PlanMonthLimit"/>. The caller has already passed the organization access check.
    /// </summary>
    public async Task<Result> CheckAsync(
        Guid organizationId,
        Guid? excludedTournamentId,
        DateOnly startDate,
        DateOnly endDate,
        CancellationToken cancellationToken)
    {
        if (await _access.IsSystemAdminAsync(cancellationToken))
        {
            return Result.Success();
        }

        var organization = await _organizations.GetByIdAsync(new OrganizationId(organizationId), cancellationToken);
        var plan = organization?.Plan ?? Plan.Initial;
        if (plan.MaxTournamentsPerMonth is null)
        {
            return Result.Success();
        }

        var others = (await _tournaments.ListByOrganizationAsync(organizationId, cancellationToken))
            .Where(t => t.Id != excludedTournamentId && !IsCancelled(t.Status))
            .Select(t => (t.StartDate, t.EndDate));

        return PlanMonthLimit.Allows(plan, startDate, endDate, others)
            ? Result.Success()
            : Result.Failure(AdminTournamentErrors.PlanMonthLimit);
    }
}
