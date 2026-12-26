namespace ZonarHub.Domain.Plans;

public readonly record struct PlanId(Guid Value)
{
    public override string ToString() => Value.ToString();
}
