using ZonarHub.Domain.Organizations;

namespace ZonarHub.Application.Features.Organizations;

/// <param name="PlanKey">Key of the organization's plan (read-only; for example <c>initial</c>).</param>
/// <param name="PlanName">Display name of the organization's plan (read-only; for example <c>Inicial</c>).</param>
public sealed record OrganizationResponse(
    Guid Id,
    Guid TenantId,
    string DisplayName,
    string? LegalName,
    string? Description,
    string Type,
    string? LogoUrl,
    bool IsActive,
    Guid CreatedByUserId,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    bool PublicProfileEnabled,
    string? WebsiteUrl,
    string? InstagramUrl,
    string? FacebookUrl,
    string? TiktokUrl,
    string? YoutubeUrl,
    string? WhatsappPhone,
    string? ContactEmail,
    string PlanKey,
    string PlanName)
{
    public static OrganizationResponse FromDomain(Organization org) =>
        new(
            org.Id.Value,
            org.TenantId,
            org.DisplayName,
            org.LegalName,
            org.Description,
            org.Type.ToString().ToLowerInvariant(),
            org.LogoUrl,
            org.IsActive,
            org.CreatedByUserId,
            org.CreatedAtUtc,
            org.UpdatedAtUtc,
            org.PublicProfile.Enabled,
            org.PublicProfile.WebsiteUrl,
            org.PublicProfile.InstagramUrl,
            org.PublicProfile.FacebookUrl,
            org.PublicProfile.TiktokUrl,
            org.PublicProfile.YoutubeUrl,
            org.PublicProfile.WhatsappPhone,
            org.PublicProfile.ContactEmail,
            org.Plan.Key,
            org.Plan.Name);
}
