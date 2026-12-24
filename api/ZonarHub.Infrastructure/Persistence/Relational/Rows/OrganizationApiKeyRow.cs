namespace ZonarHub.Infrastructure.Persistence.Relational.Rows;

/// <summary>
/// Row of <c>organization_api_keys</c>: an API key of an organization for the integration API. Holds only the SHA-256
/// hash of the key.
/// </summary>
public sealed class OrganizationApiKeyRow
{
    public Guid Id { get; set; }

    public Guid OrganizationId { get; set; }

    public string Name { get; set; } = string.Empty;

    /// <summary>Lowercase name while the key is active, null once revoked; unique per organization.</summary>
    public string? ActiveNameNormalized { get; set; }

    public string Prefix { get; set; } = string.Empty;

    public string SecretHash { get; set; } = string.Empty;

    /// <summary>Granted scopes, space-separated in ordinal order.</summary>
    public string Scopes { get; set; } = string.Empty;

    public Guid CreatedByUserId { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    public DateTime? LastUsedAtUtc { get; set; }

    public DateTime? RevokedAtUtc { get; set; }
}
