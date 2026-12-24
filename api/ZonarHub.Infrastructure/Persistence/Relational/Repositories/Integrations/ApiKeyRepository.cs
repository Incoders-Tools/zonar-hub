using Microsoft.EntityFrameworkCore;
using ZonarHub.Application.Abstractions;
using ZonarHub.Application.Features.ApiKeys;
using ZonarHub.Infrastructure.Persistence.Relational.Repositories.Registrations;
using ZonarHub.Infrastructure.Persistence.Relational.Rows;

namespace ZonarHub.Infrastructure.Persistence.Relational.Repositories.Integrations;

/// <summary>
/// EF Core store of <c>organization_api_keys</c> (T2). The active name is unique per organization through
/// <c>active_name_normalized</c> (the lowercase name while active, null once revoked: a portable unique index that
/// allows the name again after a revocation). Revocation and last use are single conditional updates. Scopes are stored
/// space-separated. Rows are never left tracked.
/// </summary>
internal sealed class ApiKeyRepository(ZonarHubDbContext context, IDatabaseErrorClassifier errors) : IApiKeyRepository
{
    private const string ActiveNameIndex = "ux_organization_api_keys_organization_active_name";

    public async Task<ApiKeyRecord> AddAsync(ApiKeyRecord apiKey, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(apiKey);

        var row = new OrganizationApiKeyRow
        {
            Id = apiKey.Id,
            OrganizationId = apiKey.OrganizationId,
            Name = apiKey.Name,
            ActiveNameNormalized = apiKey.RevokedAtUtc is null ? apiKey.Name.ToLowerInvariant() : null,
            Prefix = apiKey.Prefix,
            SecretHash = apiKey.SecretHash,
            Scopes = string.Join(' ', apiKey.Scopes),
            CreatedByUserId = apiKey.CreatedByUserId,
            CreatedAtUtc = apiKey.CreatedAtUtc,
            LastUsedAtUtc = apiKey.LastUsedAtUtc,
            RevokedAtUtc = apiKey.RevokedAtUtc,
        };
        context.OrganizationApiKeys.Add(row);
        try
        {
            await context.SaveChangesAsync(cancellationToken);
            return ToRecord(row);
        }
        catch (DbUpdateException exception) when (
            errors.Classify(exception) is { Kind: DatabaseErrorKind.UniqueViolation, ConstraintName: ActiveNameIndex })
        {
            throw new PersistenceConflictException(ApiKeyErrors.NameTaken, ActiveNameIndex, exception);
        }
        finally
        {
            context.DetachAll<OrganizationApiKeyRow>();
        }
    }

    public async Task<IReadOnlyList<ApiKeyRecord>> ListByOrganizationAsync(Guid organizationId, CancellationToken cancellationToken = default)
    {
        var rows = await context.OrganizationApiKeys.AsNoTracking()
            .Where(row => row.OrganizationId == organizationId)
            .OrderByDescending(row => row.CreatedAtUtc)
            .ThenBy(row => row.Name)
            .ToListAsync(cancellationToken);
        return rows.Select(ToRecord).ToList();
    }

    public async Task<ApiKeyRecord?> GetByIdAsync(Guid organizationId, Guid id, CancellationToken cancellationToken = default)
    {
        var row = await context.OrganizationApiKeys.AsNoTracking()
            .FirstOrDefaultAsync(key => key.Id == id && key.OrganizationId == organizationId, cancellationToken);
        return row is null ? null : ToRecord(row);
    }

    public async Task<ApiKeyRecord?> FindByPrefixAsync(string prefix, CancellationToken cancellationToken = default)
    {
        var row = await context.OrganizationApiKeys.AsNoTracking()
            .FirstOrDefaultAsync(key => key.Prefix == prefix, cancellationToken);
        return row is null ? null : ToRecord(row);
    }

    public async Task<ApiKeyRecord?> RevokeAsync(Guid organizationId, Guid id, DateTime nowUtc, CancellationToken cancellationToken = default)
    {
        await context.OrganizationApiKeys
            .Where(key => key.Id == id && key.OrganizationId == organizationId && key.RevokedAtUtc == null)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(key => key.RevokedAtUtc, nowUtc)
                    .SetProperty(key => key.ActiveNameNormalized, (string?)null),
                cancellationToken);
        return await GetByIdAsync(organizationId, id, cancellationToken);
    }

    public Task TouchLastUsedAsync(Guid id, DateTime nowUtc, DateTime staleBeforeUtc, CancellationToken cancellationToken = default) =>
        context.OrganizationApiKeys
            .Where(key => key.Id == id && (key.LastUsedAtUtc == null || key.LastUsedAtUtc < staleBeforeUtc))
            .ExecuteUpdateAsync(setters => setters.SetProperty(key => key.LastUsedAtUtc, nowUtc), cancellationToken);

    private static ApiKeyRecord ToRecord(OrganizationApiKeyRow row) => new(
        row.Id,
        row.OrganizationId,
        row.Name,
        row.Prefix,
        row.SecretHash,
        row.Scopes.Split(' ', StringSplitOptions.RemoveEmptyEntries),
        row.CreatedByUserId,
        AsUtc(row.CreatedAtUtc),
        row.LastUsedAtUtc is { } lastUsed ? AsUtc(lastUsed) : null,
        row.RevokedAtUtc is { } revoked ? AsUtc(revoked) : null);

    private static DateTime AsUtc(DateTime value) => DateTime.SpecifyKind(value, DateTimeKind.Utc);
}
