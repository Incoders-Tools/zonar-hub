using System.Security.Claims;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using ZonarHub.ApiService.Endpoints.Common;
using ZonarHub.ApiService.Security;
using ZonarHub.ApiService.Security.ApiKeys;
using ZonarHub.Application.Features.Integrations;

namespace ZonarHub.ApiService.Endpoints.Integrations;

/// <summary>
/// Integration API v1 (T2, S2) for bots and other systems that report results: header <c>X-Api-Key</c> only (a bearer
/// token is not accepted), every call limited to the key's organization and rate limited per key. 401
/// <c>integrations.unauthorized</c> for a missing, unknown or revoked key, 403 <c>integrations.insufficient_scope</c>,
/// 429 <c>integrations.rate_limited</c>. See <c>docs/api/integrations.md</c>.
/// </summary>
public static class IntegrationsV1EndpointsExtensions
{
    private const string Tag = "Integrations.v1";
    private const string RoutePrefix = "/api/integrations/v1";
    private const string IdempotencyKeyHeader = "Idempotency-Key";
    private const string ReplayedHeader = "Idempotent-Replayed";

    private const string AuthDescription =
        "Header X-Api-Key: zhk_<prefix>_<secret>. 401 integrations.unauthorized (missing, unknown or revoked key), 403 integrations.insufficient_scope, 429 integrations.rate_limited with Retry-After.";

    public static IEndpointRouteBuilder MapIntegrationsV1Endpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup(RoutePrefix)
            .WithTags(Tag)
            .AddEndpointFilter<IntegrationRateLimitFilter>();

        group.MapGet("/tournaments", ListTournamentsAsync)
            .RequireAuthorization(ApiPolicies.IntegrationTournamentsRead)
            .WithName("ListIntegrationTournaments")
            .WithSummary("List the organization's tournaments")
            .WithDescription($"Scope tournaments:read. Query status=active (default: active and not finished or cancelled) or all. Returns {{ items: [ {{ id, name, startDate, endDate, status, sport, modality }} ] }} by start date. 400 integrations.invalid_status_filter. {AuthDescription}")
            .Produces<IntegrationTournamentListResponse>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status429TooManyRequests);

        group.MapGet("/tournaments/{tournamentId:guid}/matches", ListMatchesAsync)
            .RequireAuthorization(ApiPolicies.IntegrationTournamentsRead)
            .WithName("ListIntegrationTournamentMatches")
            .WithSummary("List the playable matches of a tournament's draw")
            .WithDescription($"Scope tournaments:read. Query status=pending|played|all (default all) and participant=<text>, matched against pair and member names ignoring case and accents. Returns {{ items: [ {{ matchId, roundName, roundOrder, position, participants: [ {{ side, name, seedRank }} ], status, result }} ] }} in draw order; byes are not listed. status is played for a decided result (a goals draw included); result carries goals and penalties when recorded. 404 integrations.tournament_not_found (unknown or of another organization), 404 draws.not_found (no draw), 400 integrations.invalid_status_filter. {AuthDescription}")
            .Produces<IntegrationMatchListResponse>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status429TooManyRequests);

        group.MapPut("/tournaments/{tournamentId:guid}/matches/{matchId}/result", RecordResultAsync)
            .RequireAuthorization(ApiPolicies.IntegrationResultsWrite)
            .WithName("RecordIntegrationMatchResult")
            .WithSummary("Record a match result")
            .WithDescription($"Scope results:write. Header Idempotency-Key (required, printable ASCII, at most 255 characters). Body: the admin result body (status, sets, winnerSide, courtId, courtName, scheduledAt, startedAt, finishedAt, and goals and penalties for goals draws) plus source {{ channel: whatsapp|api|audio|other, reference?, reportedBy? }} (each text at most 200 characters). Records the result with the admin rules (bracket progression, public draw) and its origin, and returns 200 {{ match, nextMatch }}; nextMatch is the match the winner feeds, null when none. The same key with the same request within 24 hours returns the first response with header Idempotent-Replayed: true; with another request 409 integrations.idempotency_key_reused; while the first runs 409 integrations.idempotency_in_progress. A failed request does not keep the key. 400 integrations.idempotency_key_required, idempotency_key_invalid, source_required, invalid_source_channel, source_too_long and draws.results.*; 404 integrations.tournament_not_found, draws.not_found, draws.results.unknown_match; 409 draws.results.* and draws.concurrent_modification. {AuthDescription}")
            .Produces<IntegrationMatchResultResponse>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status429TooManyRequests);

        return app;
    }

    internal static async Task<IResult> ListTournamentsAsync(
        [FromQuery] string? status,
        ClaimsPrincipal user,
        ISender sender,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListIntegrationTournamentsQuery(Caller(user), status), cancellationToken);
        return result.Match(items => (IResult)TypedResults.Ok(items));
    }

    internal static async Task<IResult> ListMatchesAsync(
        Guid tournamentId,
        [FromQuery] string? status,
        [FromQuery] string? participant,
        ClaimsPrincipal user,
        ISender sender,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new ListIntegrationMatchesQuery(Caller(user), tournamentId, status, participant), cancellationToken);
        return result.Match(items => (IResult)TypedResults.Ok(items));
    }

    internal static async Task<IResult> RecordResultAsync(
        Guid tournamentId,
        string matchId,
        [FromHeader(Name = IdempotencyKeyHeader)] string? idempotencyKey,
        [FromBody] IntegrationMatchResultBody body,
        ClaimsPrincipal user,
        HttpContext httpContext,
        ISender sender,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new RecordIntegrationMatchResultCommand(Caller(user), tournamentId, matchId, idempotencyKey, body), cancellationToken);
        return result.Match(recorded =>
        {
            if (recorded.Replayed)
                httpContext.Response.Headers[ReplayedHeader] = "true";
            return (IResult)TypedResults.Ok(recorded.Response);
        });
    }

    /// <summary>The key the API key scheme authenticated; the policies guarantee both claims are present.</summary>
    private static IntegrationCaller Caller(ClaimsPrincipal user) => new(
        Guid.Parse(user.FindFirstValue(ApiKeyDefaults.ApiKeyIdClaim)!),
        Guid.Parse(user.FindFirstValue(ApiKeyDefaults.OrganizationIdClaim)!));
}
