using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using ZonarHub.ApiService.Security.ApiKeys;
using ZonarHub.Application.Features.ApiKeys;
using ZonarHub.Infrastructure.Auth;

namespace ZonarHub.ApiService.Security;

/// <summary>Authorization policies of the API.</summary>
public static class ApiPolicies
{
    public const string AdminOrAbove = "AdminOrAbove";
    public const string SystemAdminOnly = "SystemAdminOnly";

    /// <summary>An API key (scheme <see cref="ApiKeyDefaults.Scheme"/> only) with scope <c>tournaments:read</c>.</summary>
    public const string IntegrationTournamentsRead = "IntegrationTournamentsRead";

    /// <summary>An API key (scheme <see cref="ApiKeyDefaults.Scheme"/> only) with scope <c>results:write</c>.</summary>
    public const string IntegrationResultsWrite = "IntegrationResultsWrite";
}

/// <summary>
/// The API's authentication and authorization. The bearer token (JWT) is the default scheme, used by every policy that
/// names no scheme, so an API key is never accepted there. The integration policies name only the API key scheme, so
/// the authorization step re-authenticates those requests with it alone and a bearer token is ignored: the two
/// credentials never cross.
/// </summary>
internal static class ApiAuthenticationExtensions
{
    public static IServiceCollection AddApiAuthentication(this IServiceCollection services, IConfiguration configuration)
    {
        var jwtSection = configuration.GetSection(JwtOptions.SectionName);
        var jwtSecret = jwtSection["Secret"] ?? string.Empty;

        services
            .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidateAudience = true,
                    ValidateLifetime = true,
                    ValidateIssuerSigningKey = true,
                    ValidIssuer = jwtSection["Issuer"] ?? "ZonarHub",
                    ValidAudience = jwtSection["Audience"] ?? "ZonarHub",
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSecret)),
                    ClockSkew = TimeSpan.Zero,
                };
            })
            .AddScheme<AuthenticationSchemeOptions, ApiKeyAuthenticationHandler>(ApiKeyDefaults.Scheme, null);

        services.AddAuthorization(options =>
        {
            options.AddPolicy(ApiPolicies.AdminOrAbove, policy =>
                policy.RequireClaim(ClaimTypes.Role, "admin", "system_admin"));

            options.AddPolicy(ApiPolicies.SystemAdminOnly, policy =>
                policy.RequireClaim(ClaimTypes.Role, "system_admin"));

            options.AddPolicy(ApiPolicies.IntegrationTournamentsRead, policy => policy
                .AddAuthenticationSchemes(ApiKeyDefaults.Scheme)
                .RequireAuthenticatedUser()
                .RequireClaim(ApiKeyDefaults.ScopeClaim, ApiKeyScopes.TournamentsRead));

            options.AddPolicy(ApiPolicies.IntegrationResultsWrite, policy => policy
                .AddAuthenticationSchemes(ApiKeyDefaults.Scheme)
                .RequireAuthenticatedUser()
                .RequireClaim(ApiKeyDefaults.ScopeClaim, ApiKeyScopes.ResultsWrite));
        });

        return services;
    }
}
