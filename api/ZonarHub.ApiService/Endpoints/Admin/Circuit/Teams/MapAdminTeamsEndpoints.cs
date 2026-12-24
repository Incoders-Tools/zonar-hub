using MediatR;
using Microsoft.AspNetCore.Mvc;
using ZonarHub.ApiService.Endpoints.Admin.Circuit.Players;
using ZonarHub.ApiService.Endpoints.Admin.Circuit.Tournaments;
using ZonarHub.ApiService.Endpoints.Common;
using ZonarHub.Application.Common.Pagination;
using ZonarHub.Application.Features.Teams;
using ZonarHub.Domain.Common;

namespace ZonarHub.ApiService.Endpoints.Admin.Circuit.Teams;

/// <summary>
/// Teams of an organization (S1 of teams). Every endpoint applies the organization tenant rule first: system administrators
/// may manage any organization, other callers only one of their own tenant; unknown or foreign organizations return 403
/// (<c>tournaments.forbidden</c>, the tenant code shared by the circuit endpoints).
/// </summary>
public static class AdminTeamsEndpointsExtensions
{
    private const string Tag = "Admin.Teams";
    private const string RoutePrefix = "/api/admin/organizations/{organizationId:guid}/teams";

    private const string BodyDescription =
        "Body { name, sportId, categoryId?, logoUrl?, notes?, memberPlayerIds: [], captainPlayerId?, isActive (update only) }. Text is trimmed. 400 teams.* for invalid fields (name_required, name_too_long, field_too_long for logoUrl over 500 or notes over 2000 characters, too_many_members over 50, sport_not_enabled when the sport is not enabled for the organization, unknown_category, invalid_member for a member that is not a player of the organization, a rejected player or a repeated id, invalid_captain when the captain is not a member); 409 teams.name_taken when another team of the organization and sport has the name, ignoring case. Each team returns { id, organizationId, sportId, name, categoryId, logoUrl, notes, isActive, status active|pending_approval|rejected, pendingSince, captainPlayerId, members: [{ playerId, displayName, isCaptain }], createdAt, updatedAt }.";

    public static IEndpointRouteBuilder MapAdminTeamsEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup(RoutePrefix)
            .WithTags(Tag)
            .RequireAuthorization("AdminOrAbove");

        group.MapGet("/", ListAsync)
            .WithName("ListAdminTeams")
            .WithSummary("Search the organization's teams")
            .WithDescription("Query sportId, status (active, pending_approval or rejected; without it every status except rejected; 400 teams.invalid_status otherwise), search (contains on the name, case-insensitive), page (default 1) and pageSize (default 20, max 200). Returns { items, page, pageSize, totalCount, totalPages, hasPreviousPage, hasNextPage } ordered by name and id.")
            .Produces<PageResult<TeamResponse>>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        group.MapGet("/{id:guid}", GetAsync)
            .WithName("GetAdminTeam")
            .WithSummary("Get a team")
            .WithDescription("404 teams.not_found for an unknown id or a team of another organization.")
            .Produces<TeamResponse>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPost("/", CreateAsync)
            .WithName("CreateAdminTeam")
            .WithSummary("Create a team")
            .WithDescription($"Creates an active, approved team; returns 201 with the team. {BodyDescription}")
            .Produces<TeamResponse>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapPut("/{id:guid}", UpdateAsync)
            .WithName("UpdateAdminTeam")
            .WithSummary("Update a team")
            .WithDescription($"Replaces every editable field, the members, the captain and the activity; the status is kept. Registrations already made keep the members they were made with. 404 teams.not_found for an unknown id. {BodyDescription}")
            .Produces<TeamResponse>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapDelete("/{id:guid}", DeleteAsync)
            .WithName("DeleteAdminTeam")
            .WithSummary("Delete a team")
            .WithDescription("Deletes the team and its member list; returns 204. 409 teams.in_use while a pending, confirmed or waitlisted registration references it (cancel or reject it first); its rejected and cancelled registrations keep their players and lose the team reference. 404 teams.not_found for an unknown id or a team of another organization.")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapPost("/{id:guid}/approve", ApproveAsync)
            .WithName("ApproveAdminTeam")
            .WithSummary("Approve a team pending approval")
            .WithDescription("A team created on the public registration form (status pending_approval), or a rejected one, becomes active; pendingSince is cleared. Its members keep their own approval. An active team is left as it is. Returns 204. 404 teams.not_found for an unknown id or a team of another organization.")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPost("/{id:guid}/reject", RejectAsync)
            .WithName("RejectAdminTeam")
            .WithSummary("Reject a team pending approval")
            .WithDescription("A team pending approval becomes rejected: its registrations still waiting for the organizer (pending or waitlisted, in any tournament of the organization) are cancelled first, it no longer appears in the default list or the public team search, and new registrations refuse it. A rejected team is left as it is. Returns 204. 404 teams.not_found; 409 teams.invalid_status_transition for an active team; 409 registrations.concurrent_modification when a registration keeps changing meanwhile (the team then stays pending and the request can be repeated).")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        return app;
    }

    internal static async Task<IResult> ListAsync(
        Guid organizationId,
        [FromQuery] Guid? sportId,
        [FromQuery] string? status,
        [FromQuery] string? search,
        [FromQuery] int? page,
        [FromQuery] int? pageSize,
        ISender sender,
        CancellationToken cancellationToken)
    {
        var query = new SearchTeamsQuery(
            organizationId, sportId, status, search, page ?? PageRequest.DefaultPage, pageSize ?? PageRequest.DefaultPageSize);
        return AdminPlayersEndpointsExtensions.Map(await sender.Send(query, cancellationToken), teams => TypedResults.Ok(teams));
    }

    internal static async Task<IResult> GetAsync(Guid organizationId, Guid id, ISender sender, CancellationToken cancellationToken) =>
        AdminPlayersEndpointsExtensions.Map(await sender.Send(new GetTeamQuery(organizationId, id), cancellationToken), team => TypedResults.Ok(team));

    internal static async Task<IResult> CreateAsync(
        Guid organizationId,
        [FromBody] TeamBody body,
        ISender sender,
        CancellationToken cancellationToken) =>
        AdminPlayersEndpointsExtensions.Map(
            await sender.Send(new CreateTeamCommand(organizationId, body), cancellationToken),
            team => TypedResults.Created($"/api/admin/organizations/{organizationId}/teams/{team.Id}", team));

    internal static async Task<IResult> UpdateAsync(
        Guid organizationId,
        Guid id,
        [FromBody] TeamBody body,
        ISender sender,
        CancellationToken cancellationToken) =>
        AdminPlayersEndpointsExtensions.Map(
            await sender.Send(new UpdateTeamCommand(organizationId, id, body), cancellationToken), team => TypedResults.Ok(team));

    internal static async Task<IResult> DeleteAsync(Guid organizationId, Guid id, ISender sender, CancellationToken cancellationToken) =>
        Map(await sender.Send(new DeleteTeamCommand(organizationId, id), cancellationToken));

    internal static async Task<IResult> ApproveAsync(Guid organizationId, Guid id, ISender sender, CancellationToken cancellationToken) =>
        Map(await sender.Send(new ApproveTeamCommand(organizationId, id), cancellationToken));

    internal static async Task<IResult> RejectAsync(Guid organizationId, Guid id, ISender sender, CancellationToken cancellationToken) =>
        Map(await sender.Send(new RejectTeamCommand(organizationId, id), cancellationToken));

    private static IResult Map(Result result) =>
        AdminTournamentsEndpointsExtensions.IsForbidden(result.Error)
            ? AdminTournamentsEndpointsExtensions.Forbidden(result.Error)
            : result.Match(() => TypedResults.NoContent());
}
