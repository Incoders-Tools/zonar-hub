namespace ZonarHub.Infrastructure.Persistence.Relational.Rows;

/// <summary>
/// Row of <c>courts</c>: a court of a complex.
/// </summary>
public sealed class CourtRow
{
    public Guid Id { get; set; }

    public Guid ComplexId { get; set; }

    public string Name { get; set; } = string.Empty;

    public bool IsActive { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    public string? SurfaceType { get; set; }

    public bool IsIndoor { get; set; }
}
