namespace ZonarHub.Infrastructure.Persistence.Relational.Rows;

/// <summary>
/// Row of <c>players</c>: a player of an organization.
/// </summary>
public sealed class PlayerRow
{
    public Guid Id { get; set; }

    public Guid OrganizationId { get; set; }

    public Guid? UserId { get; set; }

    public string FirstName { get; set; } = string.Empty;

    public string LastName { get; set; } = string.Empty;

    /// <summary>Stored lowercase by the API so the unique index is case-insensitive.</summary>
    public string? Email { get; set; }

    public string? Phone { get; set; }

    public string? DocumentId { get; set; }

    public DateOnly? BirthDate { get; set; }

    public Guid? GenderId { get; set; }

    public Guid? CategoryId { get; set; }

    public string? Club { get; set; }

    public bool IsActive { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    public DateTime UpdatedAtUtc { get; set; }
}
