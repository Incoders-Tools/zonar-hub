using ZonarHub.Application.Features.ApiKeys;

namespace ZonarHub.Tests.Application.Integrations;

/// <summary>
/// Authentication of a presented <c>X-Api-Key</c> (T2, S2): only an exact, active key of the stored hash authenticates,
/// and its last use is written at most once per <see cref="ApiKeyAuthenticator.LastUsedResolution"/>.
/// </summary>
public class ApiKeyAuthenticatorTests
{
    [Fact]
    public async Task ActiveKey_AuthenticatesAsItsOrganizationWithItsScopes()
    {
        var h = new IntegrationTestHarness();
        var (organizationId, _) = await h.AdminOfNewOrganizationAsync();
        var key = await h.CreateKeyAsync(organizationId, "Bot", ApiKeyScopes.ResultsWrite);

        var identity = await h.Authenticator.AuthenticateAsync(key.Key, CancellationToken.None);

        Assert.NotNull(identity);
        Assert.Equal((key.Id, organizationId), (identity.ApiKeyId, identity.OrganizationId));
        Assert.Equal([ApiKeyScopes.ResultsWrite], identity.Scopes);
    }

    public static TheoryData<string> Malformed => new()
    {
        "", "   ", "zhk_", "zhk_abc_def", "Bearer zhk_abcdefghijkl_0123456789012345678901234567890123456789012",
        "zhx_abcdefghijkl_0123456789012345678901234567890123456789012",
        "zhk_abcdefghijk!_0123456789012345678901234567890123456789012",
        "zhk_abcdefghijkl_012345678901234567890123456789012345678901",
    };

    [Theory]
    [MemberData(nameof(Malformed))]
    public async Task MalformedKey_DoesNotAuthenticate(string presented)
    {
        var h = new IntegrationTestHarness();

        Assert.Null(await h.Authenticator.AuthenticateAsync(presented, CancellationToken.None));
        Assert.Null(await h.Authenticator.AuthenticateAsync(null, CancellationToken.None));
    }

    [Fact]
    public async Task UnknownPrefix_WrongSecret_OrRevokedKey_DoNotAuthenticate_AndAreNotTouched()
    {
        var h = new IntegrationTestHarness();
        var (organizationId, _) = await h.AdminOfNewOrganizationAsync();
        var key = await h.CreateKeyAsync(organizationId, "Bot", ApiKeyScopes.ResultsWrite);
        var wrongSecret = key.Key[..^1] + (key.Key[^1] == 'a' ? 'b' : 'a');
        var unknownPrefix = $"zhk_{new string('Z', 12)}_{key.Key[^43..]}";

        Assert.Null(await h.Authenticator.AuthenticateAsync(wrongSecret, CancellationToken.None));
        Assert.Null(await h.Authenticator.AuthenticateAsync(unknownPrefix, CancellationToken.None));
        await h.RevokeKey.Handle(new RevokeApiKeyCommand(organizationId, key.Id), CancellationToken.None);
        Assert.Null(await h.Authenticator.AuthenticateAsync(key.Key, CancellationToken.None));
        Assert.Empty(h.ApiKeys.Touches);
    }

    [Fact]
    public async Task LastUse_IsWrittenOnFirstUse_ThenAtMostOncePerResolution()
    {
        var h = new IntegrationTestHarness();
        var (organizationId, _) = await h.AdminOfNewOrganizationAsync();
        var key = await h.CreateKeyAsync(organizationId, "Bot", ApiKeyScopes.ResultsWrite);
        var start = IntegrationTestHarness.Now;

        await h.Authenticator.AuthenticateAsync(key.Key, CancellationToken.None);
        h.Clock.UtcNow = start.AddSeconds(30);
        await h.Authenticator.AuthenticateAsync(key.Key, CancellationToken.None);
        h.Clock.UtcNow = start.Add(ApiKeyAuthenticator.LastUsedResolution).AddSeconds(1);
        await h.Authenticator.AuthenticateAsync(key.Key, CancellationToken.None);

        Assert.Equal(TimeSpan.FromMinutes(1), ApiKeyAuthenticator.LastUsedResolution);
        Assert.Equal([start, start.AddMinutes(1).AddSeconds(1)], h.ApiKeys.Touches.Select(touch => touch.At));
        Assert.Equal(start.AddMinutes(1).AddSeconds(1), h.ApiKeys.Rows[0].LastUsedAtUtc);
    }

    [Fact]
    public void Token_HashIsTheLowercaseSha256OfTheKey_AndMatchesOnlyThatKey()
    {
        var generated = ApiKeyToken.Generate();

        Assert.True(ApiKeyToken.TryGetPrefix(generated.Key, out var prefix));
        Assert.Equal(generated.Prefix, prefix);
        Assert.Equal(
            Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(generated.Key))),
            ApiKeyToken.Hash(generated.Key));
        Assert.True(ApiKeyToken.Matches(generated.Key, ApiKeyToken.Hash(generated.Key)));
        Assert.False(ApiKeyToken.Matches(generated.Key + "x", ApiKeyToken.Hash(generated.Key)));
        Assert.False(ApiKeyToken.Matches(generated.Key, "not-a-hash"));
    }
}
