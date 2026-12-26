namespace ZonarHub.Infrastructure.Persistence.Relational.Rows;

/// <summary>
/// Row of <c>plans</c>: a plan of the fixed catalog that organizations are assigned to.
/// </summary>
public sealed class PlanRow
{
    public Guid Id { get; set; }

    public string Key { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    /// <summary>Most non-cancelled tournaments per calendar month; null is unlimited.</summary>
    public int? MaxTournamentsPerMonth { get; set; }
}
