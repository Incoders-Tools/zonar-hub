using Microsoft.EntityFrameworkCore;
using ZonarHub.Application.Abstractions;
using ZonarHub.Domain.Tenants;
using ZonarHub.Infrastructure.Persistence.Relational.Rows;

namespace ZonarHub.Infrastructure.Persistence.Relational.Repositories.Tenancy;

/// <summary>
/// <see cref="ITenantRepository"/> over <c>tenants</c>. Adds and updates are tracked and committed by the unit of work.
/// </summary>
internal sealed class TenantRepository(ZonarHubDbContext context) : ITenantRepository
{
    public async Task<Tenant?> GetByIdAsync(TenantId id, CancellationToken cancellationToken = default)
    {
        var row = await context.Tenants.AsNoTracking().FirstOrDefaultAsync(t => t.Id == id.Value, cancellationToken);
        return row is null ? null : ToDomain(row);
    }

    public async Task<Tenant?> GetByContactEmailAsync(string contactEmail, CancellationToken cancellationToken = default)
    {
        var email = contactEmail.Trim().ToLowerInvariant();
        var row = await context.Tenants.AsNoTracking()
            .FirstOrDefaultAsync(t => t.ContactEmail == email, cancellationToken);
        return row is null ? null : ToDomain(row);
    }

    public Task AddAsync(Tenant tenant, CancellationToken cancellationToken = default)
    {
        context.Tenants.Add(ToRow(tenant));
        return Task.CompletedTask;
    }

    public void Update(Tenant tenant)
    {
        var id = tenant.Id.Value;
        TrackedRows.Update(context, ToRow(tenant), row => row.Id == id, nameof(TenantRow.CreatedAtUtc));
    }

    private static Tenant ToDomain(TenantRow row) => Tenant.Reconstitute(
        new TenantId(row.Id),
        row.Name,
        row.Key,
        row.ContactEmail,
        ParsePlanType(row.PlanType),
        row.IsActive,
        row.CreatedAtUtc,
        row.UpdatedAtUtc);

    private static TenantRow ToRow(Tenant tenant) => new()
    {
        Id = tenant.Id.Value,
        Name = tenant.Name,
        Key = tenant.Key,
        ContactEmail = tenant.ContactEmail,
        PlanType = ToStoragePlanType(tenant.PlanType),
        IsActive = tenant.IsActive,
        CreatedAtUtc = tenant.CreatedAtUtc,
        UpdatedAtUtc = tenant.UpdatedAtUtc,
    };

    private static TenantPlanType ParsePlanType(string value) => value.ToLowerInvariant() switch
    {
        "starter" => TenantPlanType.Starter,
        "pro" => TenantPlanType.Pro,
        "enterprise" => TenantPlanType.Enterprise,
        "single_use" => TenantPlanType.SingleUse,
        "singleuse" => TenantPlanType.SingleUse,
        _ => TenantPlanType.Starter,
    };

    private static string ToStoragePlanType(TenantPlanType value) => value switch
    {
        TenantPlanType.Starter => "starter",
        TenantPlanType.Pro => "pro",
        TenantPlanType.Enterprise => "enterprise",
        TenantPlanType.SingleUse => "single_use",
        _ => "starter",
    };
}
