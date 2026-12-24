using ZonarHub.Domain.Common;

namespace ZonarHub.Application.Features.ApiKeys;

/// <summary>
/// Errors of the API key use cases (T2): codes <c>api_keys.{name}</c>, message keys <c>api_keys.errors.{name}</c>.
/// Access to the organization fails with <c>tournaments.forbidden</c>, the shared organization access rule.
/// </summary>
public static class ApiKeyErrors
{
    public static readonly Error NameRequired = Error.Validation("api_keys.name_required", "api_keys.errors.name_required");

    public static readonly Error NameTooLong = Error.Validation("api_keys.name_too_long", "api_keys.errors.name_too_long");

    /// <summary>Another active key of the organization has the name (any case).</summary>
    public static readonly Error NameTaken = Error.Conflict("api_keys.name_taken", "api_keys.errors.name_taken");

    public static readonly Error ScopesRequired = Error.Validation("api_keys.scopes_required", "api_keys.errors.scopes_required");

    /// <summary>A scope is not one of <see cref="ApiKeyScopes.All"/> (exact, lowercase).</summary>
    public static readonly Error InvalidScope = Error.Validation("api_keys.invalid_scope", "api_keys.errors.invalid_scope");

    /// <summary>The organization has no key with this id.</summary>
    public static readonly Error NotFound = Error.NotFound("api_keys.not_found", "api_keys.errors.not_found");
}

/// <summary>Body of <c>POST /api/admin/organizations/{organizationId}/api-keys</c>.</summary>
/// <param name="Name">Required, trimmed, at most 100 characters; unique among the organization's active keys (any case).</param>
/// <param name="Scopes">At least one of <c>tournaments:read</c> and <c>results:write</c>; repeated scopes count once.</param>
public sealed record CreateApiKeyBody(string? Name, IReadOnlyList<string?>? Scopes);

/// <summary>A created key. <see cref="Key"/> is the full key, returned only here: store it, it cannot be read again.</summary>
public sealed record CreatedApiKeyResponse(
    Guid Id,
    string Name,
    string Prefix,
    IReadOnlyList<string> Scopes,
    DateTime CreatedAtUtc,
    DateTime? LastUsedAtUtc,
    DateTime? RevokedAtUtc,
    string Key);

/// <summary>A listed key; never carries the key or its hash. Times are UTC.</summary>
/// <param name="Prefix">Public part of the key (<c>zhk_&lt;prefix&gt;_…</c>), to recognize it.</param>
/// <param name="LastUsedAtUtc">Last authenticated call, updated at most once per minute; null when never used.</param>
/// <param name="RevokedAtUtc">When it was revoked; null while active.</param>
/// <param name="CreatedBy">Full name of the creator (their email when they have none); null when the user no longer exists.</param>
/// <param name="CreatedByUserId">Id of the user who created the key.</param>
public sealed record ApiKeyResponse(
    Guid Id,
    string Name,
    string Prefix,
    IReadOnlyList<string> Scopes,
    DateTime CreatedAtUtc,
    DateTime? LastUsedAtUtc,
    DateTime? RevokedAtUtc,
    string? CreatedBy,
    Guid? CreatedByUserId);

/// <summary>The organization's keys, newest first.</summary>
public sealed record ApiKeyListResponse(IReadOnlyList<ApiKeyResponse> Items);
