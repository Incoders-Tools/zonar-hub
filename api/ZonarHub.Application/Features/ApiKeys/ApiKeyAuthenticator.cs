using ZonarHub.Application.Abstractions;

namespace ZonarHub.Application.Features.ApiKeys;

/// <summary>An authenticated API key: the organization it acts for and its scopes.</summary>
public sealed record ApiKeyIdentity(Guid ApiKeyId, Guid OrganizationId, IReadOnlyList<string> Scopes);

/// <summary>
/// Authenticates a presented <c>X-Api-Key</c> (T2). A key authenticates only when it has the exact format, its prefix
/// is stored, its hash matches in constant time and it is not revoked; every other case returns null without saying
/// which, so callers answer all of them the same way. A successful call records the key's last use at most once per
/// <see cref="LastUsedResolution"/>.
/// </summary>
public sealed class ApiKeyAuthenticator(IApiKeyRepository keys, IClock clock)
{
    /// <summary>How stale the stored last use may get before a call writes it again.</summary>
    public static readonly TimeSpan LastUsedResolution = TimeSpan.FromMinutes(1);

    public async Task<ApiKeyIdentity?> AuthenticateAsync(string? presented, CancellationToken cancellationToken)
    {
        if (!ApiKeyToken.TryGetPrefix(presented, out var prefix))
            return null;

        var key = await keys.FindByPrefixAsync(prefix, cancellationToken);
        if (key is null || !ApiKeyToken.Matches(presented!, key.SecretHash) || key.RevokedAtUtc is not null)
            return null;

        var now = clock.UtcNow;
        var staleBefore = now - LastUsedResolution;
        if (key.LastUsedAtUtc is not { } lastUsed || lastUsed < staleBefore)
            await keys.TouchLastUsedAsync(key.Id, now, staleBefore, cancellationToken);

        return new ApiKeyIdentity(key.Id, key.OrganizationId, key.Scopes);
    }
}
