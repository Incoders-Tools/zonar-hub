using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;
using ZonarHub.Application.Features.ApiKeys;

namespace ZonarHub.ApiService.Security.ApiKeys;

/// <summary>Names of the API key authentication scheme (T2).</summary>
public static class ApiKeyDefaults
{
    /// <summary>The scheme; never the default one, so only endpoints that name it accept an API key.</summary>
    public const string Scheme = "ApiKey";

    /// <summary>Request header that carries the key.</summary>
    public const string HeaderName = "X-Api-Key";

    /// <summary>Claim with the authenticated key's id.</summary>
    public const string ApiKeyIdClaim = "zonarhub:api_key_id";

    /// <summary>Claim with the organization the key acts for.</summary>
    public const string OrganizationIdClaim = "zonarhub:organization_id";

    /// <summary>One claim per granted scope.</summary>
    public const string ScopeClaim = "scope";
}

/// <summary>
/// Authenticates <c>X-Api-Key</c> through <see cref="ApiKeyAuthenticator"/>. A missing, repeated, malformed, unknown,
/// wrong or revoked key fails the same way: the challenge is one 401 problem (<c>integrations.unauthorized</c>) with
/// <c>WWW-Authenticate: ApiKey</c>, so the response never tells which case it was. A missing scope is a 403 problem
/// (<c>integrations.insufficient_scope</c>). The principal carries no user id, so user-based code never mistakes a key
/// for a user.
/// </summary>
internal sealed class ApiKeyAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    ApiKeyAuthenticator authenticator)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var values = Request.Headers[ApiKeyDefaults.HeaderName];
        if (values.Count == 0)
            return AuthenticateResult.NoResult();
        if (values.Count > 1)
            return AuthenticateResult.Fail("More than one API key header.");

        var identity = await authenticator.AuthenticateAsync(values[0], Context.RequestAborted);
        if (identity is null)
        {
            Logger.LogInformation("Rejected an integration API key.");
            return AuthenticateResult.Fail("Invalid API key.");
        }

        var claims = new List<Claim>
        {
            new(ApiKeyDefaults.ApiKeyIdClaim, identity.ApiKeyId.ToString()),
            new(ApiKeyDefaults.OrganizationIdClaim, identity.OrganizationId.ToString()),
        };
        claims.AddRange(identity.Scopes.Select(scope => new Claim(ApiKeyDefaults.ScopeClaim, scope)));
        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, Scheme.Name));
        return AuthenticateResult.Success(new AuthenticationTicket(principal, Scheme.Name));
    }

    protected override Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        Response.Headers.WWWAuthenticate = ApiKeyDefaults.Scheme;
        return WriteProblemAsync(StatusCodes.Status401Unauthorized, "Unauthorized", "integrations.unauthorized");
    }

    protected override Task HandleForbiddenAsync(AuthenticationProperties properties) =>
        WriteProblemAsync(StatusCodes.Status403Forbidden, "Forbidden", "integrations.insufficient_scope");

    private Task WriteProblemAsync(int status, string title, string code) =>
        TypedResults.Problem(
                title: title,
                detail: code.Replace("integrations.", "integrations.errors.", StringComparison.Ordinal),
                statusCode: status,
                extensions: new Dictionary<string, object?> { ["code"] = code })
            .ExecuteAsync(Context);
}
