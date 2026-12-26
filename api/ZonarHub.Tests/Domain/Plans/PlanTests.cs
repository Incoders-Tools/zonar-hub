using ZonarHub.Domain.Organizations;
using ZonarHub.Domain.Plans;

namespace ZonarHub.Tests.Domain.Plans;

public class PlanTests
{
    private static readonly DateTime Now = new(2026, 5, 1, 8, 0, 0, DateTimeKind.Utc);

    private static DateOnly D(int year, int month, int day) => new(year, month, day);

    [Fact]
    public void Initial_IsTheSeededOneTournamentPerMonthPlan()
    {
        Assert.Equal(
            (Guid.Parse("8c1f3a52-6d0e-4b7a-9f21-3e5d7a9b0c14"), "initial", "Inicial", (int?)1),
            (Plan.Initial.Id.Value, Plan.Initial.Key, Plan.Initial.Name, Plan.Initial.MaxTournamentsPerMonth));
    }

    [Fact]
    public void NewOrganization_GetsTheInitialPlan()
    {
        var organization = Organization.Create(
            OrganizationId.New(), Guid.NewGuid(), "Club", null, null, OrganizationType.Estandar, null, Guid.NewGuid(), Now).Value;

        Assert.Same(Plan.Initial, organization.Plan);
    }

    [Fact]
    public void ReconstitutedOrganization_KeepsItsPlan_AndDefaultsToTheInitialOne()
    {
        var pro = Plan.Reconstitute(new PlanId(Guid.NewGuid()), "pro", "Pro", null);

        var withPlan = Organization.Reconstitute(
            OrganizationId.New(), Guid.NewGuid(), "Club", null, null, OrganizationType.Estandar, null, true, Guid.NewGuid(), Now, Now, plan: pro);
        var withoutPlan = Organization.Reconstitute(
            OrganizationId.New(), Guid.NewGuid(), "Club", null, null, OrganizationType.Estandar, null, true, Guid.NewGuid(), Now, Now);

        Assert.Same(pro, withPlan.Plan);
        Assert.Same(Plan.Initial, withoutPlan.Plan);
    }

    [Fact]
    public void Allows_FreeMonth()
    {
        Assert.True(PlanMonthLimit.Allows(Plan.Initial, D(2026, 7, 1), D(2026, 7, 3), [(D(2026, 6, 1), D(2026, 6, 30))]));
    }

    [Fact]
    public void Allows_NoOtherTournament()
    {
        Assert.True(PlanMonthLimit.Allows(Plan.Initial, D(2026, 7, 1), D(2026, 7, 3), []));
    }

    [Fact]
    public void Refuses_SameMonth()
    {
        Assert.False(PlanMonthLimit.Allows(Plan.Initial, D(2026, 6, 20), D(2026, 6, 21), [(D(2026, 6, 1), D(2026, 6, 2))]));
    }

    [Fact]
    public void Refuses_WhenAnyTouchedMonthIsOccupied_IncludingAcrossTheYearEnd()
    {
        Assert.False(PlanMonthLimit.Allows(Plan.Initial, D(2026, 12, 28), D(2027, 1, 2), [(D(2027, 1, 20), D(2027, 1, 21))]));
        Assert.False(PlanMonthLimit.Allows(Plan.Initial, D(2027, 1, 5), D(2027, 1, 6), [(D(2026, 12, 30), D(2027, 1, 1))]));
        Assert.True(PlanMonthLimit.Allows(Plan.Initial, D(2027, 2, 1), D(2027, 2, 1), [(D(2026, 12, 30), D(2027, 1, 31))]));
    }

    [Fact]
    public void Refuses_ATournamentThatSpansAnOccupiedMiddleMonth()
    {
        Assert.False(PlanMonthLimit.Allows(Plan.Initial, D(2026, 5, 30), D(2026, 7, 1), [(D(2026, 6, 15), D(2026, 6, 15))]));
    }

    [Fact]
    public void Unlimited_AllowsAnything()
    {
        var unlimited = Plan.Reconstitute(new PlanId(Guid.NewGuid()), "pro", "Pro", null);

        Assert.True(PlanMonthLimit.Allows(unlimited, D(2026, 6, 1), D(2026, 6, 2), [(D(2026, 6, 1), D(2026, 6, 2)), (D(2026, 6, 5), D(2026, 6, 6))]));
    }

    [Fact]
    public void LimitOfTwo_RefusesOnlyWhenTwoOthersShareAMonth()
    {
        var duo = Plan.Reconstitute(new PlanId(Guid.NewGuid()), "duo", "Duo", 2);

        Assert.True(PlanMonthLimit.Allows(duo, D(2026, 6, 1), D(2026, 6, 2), [(D(2026, 6, 10), D(2026, 6, 11)), (D(2026, 7, 1), D(2026, 7, 1))]));
        Assert.False(PlanMonthLimit.Allows(duo, D(2026, 6, 1), D(2026, 6, 2), [(D(2026, 6, 10), D(2026, 6, 11)), (D(2026, 5, 30), D(2026, 6, 1))]));
    }

    [Fact]
    public void LimitOfZero_RefusesEvenAnEmptyMonth()
    {
        var none = Plan.Reconstitute(new PlanId(Guid.NewGuid()), "none", "None", 0);

        Assert.False(PlanMonthLimit.Allows(none, D(2026, 6, 1), D(2026, 6, 2), []));
    }

    [Fact]
    public void Allows_NullArguments_Throw()
    {
        Assert.Throws<ArgumentNullException>(() => PlanMonthLimit.Allows(null!, D(2026, 6, 1), D(2026, 6, 2), []));
        Assert.Throws<ArgumentNullException>(() => PlanMonthLimit.Allows(Plan.Initial, D(2026, 6, 1), D(2026, 6, 2), null!));
    }
}
