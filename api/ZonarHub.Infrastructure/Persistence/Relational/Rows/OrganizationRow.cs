namespace ZonarHub.Infrastructure.Persistence.Relational.Rows;

/// <summary>
/// Row of <c>organizations</c>: an organization owned by a tenant.
/// </summary>
public sealed class OrganizationRow
{
    public Guid Id { get; set; }

    public Guid TenantId { get; set; }

    public string DisplayName { get; set; } = string.Empty;

    public string? LegalName { get; set; }

    public string? Description { get; set; }

    public string Type { get; set; } = string.Empty;

    public string? LogoUrl { get; set; }

    public bool IsActive { get; set; }

    /// <summary>The organization's plan (<c>plans</c>); an insert without one gets the initial plan from the column default.</summary>
    public Guid PlanId { get; set; }

    public Guid CreatedByUserId { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    public DateTime UpdatedAtUtc { get; set; }

    public bool PublicProfileEnabled { get; set; }

    public string? WebsiteUrl { get; set; }

    public string? InstagramUrl { get; set; }

    public string? FacebookUrl { get; set; }

    public string? TiktokUrl { get; set; }

    public string? YoutubeUrl { get; set; }

    public string? WhatsappPhone { get; set; }

    public string? ContactEmail { get; set; }
}
