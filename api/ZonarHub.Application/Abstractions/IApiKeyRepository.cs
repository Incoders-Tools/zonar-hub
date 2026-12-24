namespace ZonarHub.Application.Abstractions;

/// <summary>
/// Store of the organization API keys of the integration API (T2). Only the SHA-256 hash of a key is stored, never the
/// key. A key of another organization is reported as missing. Writes are immediate (no unit of work).
/// </summary>
public interface IApiKeyRepository
{
    /// <summary>Inserts the key and returns it as stored.</summary>
    /// <exception cref="PersistenceConflictException">
    /// <c>ApiKeyErrors.NameTaken</c> when another active key of the organization has the name (any case).
    /// </exception>
    Task<ApiKeyRecord> AddAsync(ApiKeyRecord apiKey, CancellationToken cancellationToken = default);

    /// <summary>Every key of the organization, active or revoked, newest first.</summary>
    Task<IReadOnlyList<ApiKeyRecord>> ListByOrganizationAsync(Guid organizationId, CancellationToken cancellationToken = default);

    /// <summary>The organization's key, or null.</summary>
    Task<ApiKeyRecord?> GetByIdAsync(Guid organizationId, Guid id, CancellationToken cancellationToken = default);

    /// <summary>The key with this public prefix, active or revoked, or null.</summary>
    Task<ApiKeyRecord?> FindByPrefixAsync(string prefix, CancellationToken cancellationToken = default);

    /// <summary>
    /// Revokes the organization's key at <paramref name="nowUtc"/> and returns it; a revoked key keeps its first
    /// revocation time. Null when the organization has no such key.
    /// </summary>
    Task<ApiKeyRecord?> RevokeAsync(Guid organizationId, Guid id, DateTime nowUtc, CancellationToken cancellationToken = default);

    /// <summary>
    /// Sets the key's last use to <paramref name="nowUtc"/> only when it has none or it is older than
    /// <paramref name="staleBeforeUtc"/>, in one conditional statement, so frequent calls do not write each time.
    /// </summary>
    Task TouchLastUsedAsync(Guid id, DateTime nowUtc, DateTime staleBeforeUtc, CancellationToken cancellationToken = default);
}

/// <summary>A stored API key. Times are UTC.</summary>
/// <param name="Prefix">Public part of the key, unique; shown in the admin list and used to find the key.</param>
/// <param name="SecretHash">Lowercase hexadecimal SHA-256 of the full key.</param>
/// <param name="Scopes">Granted scopes in ordinal order (<c>ApiKeyScopes</c>).</param>
public sealed record ApiKeyRecord(
    Guid Id,
    Guid OrganizationId,
    string Name,
    string Prefix,
    string SecretHash,
    IReadOnlyList<string> Scopes,
    Guid CreatedByUserId,
    DateTime CreatedAtUtc,
    DateTime? LastUsedAtUtc,
    DateTime? RevokedAtUtc);
