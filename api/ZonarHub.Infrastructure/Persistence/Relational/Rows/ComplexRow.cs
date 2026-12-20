namespace ZonarHub.Infrastructure.Persistence.Relational.Rows;

/// <summary>
/// Row of <c>complexes</c>: a sports complex of an organization.
/// </summary>
public sealed class ComplexRow
{
    public Guid Id { get; set; }

    public Guid OrganizationId { get; set; }

    public string Name { get; set; } = string.Empty;

    public string Address { get; set; } = string.Empty;

    public string? Location { get; set; }

    public bool IsActive { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    public DateTime UpdatedAtUtc { get; set; }

    public string? Key { get; set; }

    public int SortOrder { get; set; }

    public int Preponderance { get; set; }

    public string? Description { get; set; }

    public string? LogoImagePath { get; set; }

    public string? CoverImagePath { get; set; }

    public string? LayoutDiagramPath { get; set; }
}
