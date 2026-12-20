using Microsoft.EntityFrameworkCore;
using ZonarHub.Application.Abstractions;
using ZonarHub.Domain.Organizations;
using ZonarHub.Infrastructure.Persistence.Relational.Rows;

namespace ZonarHub.Infrastructure.Persistence.Relational.Repositories.Tenancy;

/// <summary>
/// <see cref="IOrganizationRepository"/> over <c>organizations</c>. Adds, updates and removals are tracked and
/// committed by the unit of work.
/// </summary>
internal sealed class OrganizationRepository(ZonarHubDbContext context) : IOrganizationRepository
{
    public async Task<Organization?> GetByIdAsync(OrganizationId id, CancellationToken cancellationToken = default)
    {
        var row = await context.Organizations.AsNoTracking()
            .FirstOrDefaultAsync(o => o.Id == id.Value, cancellationToken);
        return row is null ? null : ToDomain(row);
    }

    public async Task<Organization?> GetByTenantAndDisplayNameAsync(
        Guid tenantId,
        string displayName,
        CancellationToken cancellationToken = default)
    {
        var name = displayName.Trim().ToLowerInvariant();
        var row = await context.Organizations.AsNoTracking()
            .FirstOrDefaultAsync(o => o.TenantId == tenantId && o.DisplayName.ToLower() == name, cancellationToken);
        return row is null ? null : ToDomain(row);
    }

    /// <summary>
    /// Filters, counts and pages; pages are ordered by creation time, then id.
    /// </summary>
    public async Task<(IReadOnlyList<Organization> Items, int TotalCount)> ListAsync(
        OrganizationQuery query,
        CancellationToken cancellationToken = default)
    {
        var rows = context.Organizations.AsNoTracking();

        if (query.TenantId is { } tenantId)
        {
            rows = rows.Where(o => o.TenantId == tenantId);
        }

        if (SearchText.ContainsNeedle(query.DisplayNameContains) is { } needle)
        {
            rows = rows.Where(o => o.DisplayName.ToLower().Contains(needle));
        }

        if (!string.IsNullOrWhiteSpace(query.Type))
        {
            var type = query.Type.ToLowerInvariant().Trim();
            rows = rows.Where(o => o.Type == type);
        }

        if (query.IsActive is { } isActive)
        {
            rows = rows.Where(o => o.IsActive == isActive);
        }

        var totalCount = await rows.CountAsync(cancellationToken);
        var page = await rows
            .OrderBy(o => o.CreatedAtUtc)
            .ThenBy(o => o.Id)
            .Skip(Math.Max(0, query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .ToListAsync(cancellationToken);

        return (page.Select(ToDomain).ToList(), totalCount);
    }

    public Task AddAsync(Organization organization, CancellationToken cancellationToken = default)
    {
        context.Organizations.Add(ToRow(organization));
        return Task.CompletedTask;
    }

    public void Update(Organization organization)
    {
        var id = organization.Id.Value;
        TrackedRows.Update(
            context,
            ToRow(organization),
            row => row.Id == id,
            nameof(OrganizationRow.TenantId),
            nameof(OrganizationRow.CreatedByUserId),
            nameof(OrganizationRow.CreatedAtUtc));
    }

    public void Remove(Organization organization)
    {
        var id = organization.Id.Value;
        TrackedRows.Remove(context, new OrganizationRow { Id = id }, row => row.Id == id);
    }

    private static Organization ToDomain(OrganizationRow row) => Organization.Reconstitute(
        new OrganizationId(row.Id),
        row.TenantId,
        row.DisplayName,
        row.LegalName,
        row.Description,
        Enum.Parse<OrganizationType>(row.Type, ignoreCase: true),
        row.LogoUrl,
        row.IsActive,
        row.CreatedByUserId,
        row.CreatedAtUtc,
        row.UpdatedAtUtc,
        OrganizationPublicProfile.Create(
            row.PublicProfileEnabled,
            row.WebsiteUrl,
            row.InstagramUrl,
            row.FacebookUrl,
            row.TiktokUrl,
            row.YoutubeUrl,
            row.WhatsappPhone,
            row.ContactEmail));

    private static OrganizationRow ToRow(Organization organization) => new()
    {
        Id = organization.Id.Value,
        TenantId = organization.TenantId,
        DisplayName = organization.DisplayName,
        LegalName = organization.LegalName,
        Description = organization.Description,
        Type = organization.Type.ToString().ToLowerInvariant(),
        LogoUrl = organization.LogoUrl,
        IsActive = organization.IsActive,
        CreatedByUserId = organization.CreatedByUserId,
        CreatedAtUtc = organization.CreatedAtUtc,
        UpdatedAtUtc = organization.UpdatedAtUtc,
        PublicProfileEnabled = organization.PublicProfile.Enabled,
        WebsiteUrl = organization.PublicProfile.WebsiteUrl,
        InstagramUrl = organization.PublicProfile.InstagramUrl,
        FacebookUrl = organization.PublicProfile.FacebookUrl,
        TiktokUrl = organization.PublicProfile.TiktokUrl,
        YoutubeUrl = organization.PublicProfile.YoutubeUrl,
        WhatsappPhone = organization.PublicProfile.WhatsappPhone,
        ContactEmail = organization.PublicProfile.ContactEmail,
    };
}
