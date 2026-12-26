using ZonarHub.Domain.Common;

namespace ZonarHub.Domain.Plans;

/// <summary>
/// The subscription plan of an organization: what its tournaments may do. Plans are a fixed catalog seeded by the
/// model; every organization has exactly one, <see cref="Initial"/> unless another one is assigned.
/// </summary>
public sealed class Plan : Entity<PlanId>
{
    /// <summary>Key of the plan every new organization gets.</summary>
    public const string InitialKey = "initial";

    /// <summary>Fixed id of the seeded <see cref="Initial"/> plan (the <c>plans</c> seed row and the column default).</summary>
    public static readonly PlanId InitialId = new(Guid.Parse("8c1f3a52-6d0e-4b7a-9f21-3e5d7a9b0c14"));

    /// <summary>The initial plan: one tournament per calendar month.</summary>
    public static Plan Initial { get; } = new(InitialId, InitialKey, "Inicial", 1);

    private Plan(PlanId id, string key, string name, int? maxTournamentsPerMonth) : base(id)
    {
        Key = key;
        Name = name;
        MaxTournamentsPerMonth = maxTournamentsPerMonth;
    }

    public string Key { get; }

    public string Name { get; }

    /// <summary>Most non-cancelled tournaments the organization may have in one calendar month; null is unlimited.</summary>
    public int? MaxTournamentsPerMonth { get; }

    public static Plan Reconstitute(PlanId id, string key, string name, int? maxTournamentsPerMonth) =>
        new(id, key, name, maxTournamentsPerMonth);
}
