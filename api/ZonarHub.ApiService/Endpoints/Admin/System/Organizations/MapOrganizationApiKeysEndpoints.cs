using MediatR;
using Microsoft.AspNetCore.Mvc;
using ZonarHub.ApiService.Endpoints.Admin.Circuit.Tournaments;
using ZonarHub.ApiService.Endpoints.Common;
using ZonarHub.ApiService.Security;
using ZonarHub.Application.Features.ApiKeys;

namespace ZonarHub.ApiService.Endpoints.Admin.System.Organizations;

/// <summary>
/// API keys of an organization for the integration API (T2): bearer token with policy AdminOrAbove and access to the
/// organization (system administrators any; other administrators those of their tenant), otherwise 403
/// <c>tournaments.forbidden</c>. API keys are not accepted here.
/// </summary>
public static class OrganizationApiKeysEndpointsExtensions
{
    private const string Tag = "Admin.Organizations.ApiKeys";
    private const string RoutePrefix = "/api/admin/organizations/{organizationId:guid}/api-keys";

    public static IEndpointRouteBuilder MapOrganizationApiKeysEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup(RoutePrefix)
            .WithTags(Tag)
            .RequireAuthorization(ApiPolicies.AdminOrAbove);

        group.MapPost("/", CreateAsync)
            .WithName("CreateOrganizationApiKey")
            .WithSummary("Create an API key of the organization")
            .WithDescription("Body { name, scopes }. name is required (trimmed, at most 100 characters) and unique among the organization's active keys in any case (409 api_keys.name_taken); scopes is a non-empty subset of tournaments:read and results:write (400 api_keys.scopes_required, api_keys.invalid_scope; repeated scopes count once). Returns 201 { id, name, prefix, scopes, createdAtUtc, lastUsedAtUtc: null, revokedAtUtc: null, key }: key (zhk_<prefix>_<secret>) is shown only in this response and only its hash is stored. 400 api_keys.name_required, api_keys.name_too_long.")
            .Produces<CreatedApiKeyResponse>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapGet("/", ListAsync)
            .WithName("ListOrganizationApiKeys")
            .WithSummary("List the organization's API keys")
            .WithDescription("Returns { items: [ { id, name, prefix, scopes, createdAtUtc, lastUsedAtUtc, revokedAtUtc, createdBy, createdByUserId } ] }, newest first, active and revoked. Never returns the key or its hash. lastUsedAtUtc is updated at most once per minute; createdBy is the creator's name (email when they have none, null when the user no longer exists).")
            .Produces<ApiKeyListResponse>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        group.MapPost("/{apiKeyId:guid}/revoke", RevokeAsync)
            .WithName("RevokeOrganizationApiKey")
            .WithSummary("Revoke an API key")
            .WithDescription("Revokes the key: its next call to the integration API is 401. Idempotent: revoking a revoked key returns 204 and keeps the first revocation time. 404 api_keys.not_found for an unknown id or a key of another organization.")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);

        return app;
    }

    internal static async Task<IResult> CreateAsync(
        Guid organizationId,
        [FromBody] CreateApiKeyBody body,
        ISender sender,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CreateApiKeyCommand(organizationId, body), cancellationToken);
        return AdminTournamentsEndpointsExtensions.IsForbidden(result.Error)
            ? AdminTournamentsEndpointsExtensions.Forbidden(result.Error)
            : result.Match(key => TypedResults.Created($"/api/admin/organizations/{organizationId}/api-keys/{key.Id}", key));
    }

    internal static async Task<IResult> ListAsync(Guid organizationId, ISender sender, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListApiKeysQuery(organizationId), cancellationToken);
        return AdminTournamentsEndpointsExtensions.IsForbidden(result.Error)
            ? AdminTournamentsEndpointsExtensions.Forbidden(result.Error)
            : result.Match(keys => (IResult)TypedResults.Ok(keys));
    }

    internal static async Task<IResult> RevokeAsync(
        Guid organizationId,
        Guid apiKeyId,
        ISender sender,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(new RevokeApiKeyCommand(organizationId, apiKeyId), cancellationToken);
        return AdminTournamentsEndpointsExtensions.IsForbidden(result.Error)
            ? AdminTournamentsEndpointsExtensions.Forbidden(result.Error)
            : result.Match(() => (IResult)TypedResults.NoContent());
    }
}
