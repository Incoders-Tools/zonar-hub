using MediatR;
using Microsoft.AspNetCore.Mvc;
using ZonarHub.ApiService.Endpoints.Common;
using ZonarHub.Application.Features.AdminTournaments;
using ZonarHub.Application.Features.AdminTournaments.Create;
using ZonarHub.Application.Features.AdminTournaments.Delete;
using ZonarHub.Application.Features.AdminTournaments.GetAll;
using ZonarHub.Application.Features.AdminTournaments.GetById;
using ZonarHub.Application.Features.AdminTournaments.Update;
using ZonarHub.Domain.Common;

namespace ZonarHub.ApiService.Endpoints.Admin.Circuit.Tournaments;

public static class AdminTournamentsEndpointsExtensions
{
    private const string Tag = "Admin.Tournaments";
    private const string RoutePrefix = "/api/admin/tournaments";

    public static IEndpointRouteBuilder MapAdminTournamentsEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup(RoutePrefix)
            .WithTags(Tag)
            .RequireAuthorization("AdminOrAbove");

        group.MapGet("/", GetAllAsync)
            .WithName("GetAdminTournaments")
            .WithSummary("List tournaments for the active organization")
            .WithDescription("System administrators may list any organization; other callers only an organization of their own tenant. Unknown or foreign organizations return 403.")
            .Produces<TournamentListResponse>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        group.MapGet("/{id:guid}", GetByIdAsync)
            .WithName("GetAdminTournamentById")
            .WithSummary("Get a tournament by id")
            .WithDescription("Unknown ids return 404. A tournament of an organization outside the caller's tenant returns 403; system administrators may read any tournament.")
            .Produces<TournamentResponse>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPost("/", CreateAsync)
            .WithName("CreateAdminTournament")
            .WithSummary("Create a tournament")
            .WithDescription("System administrators may create in any organization; other callers only in an organization of their own tenant. Unknown or foreign organizations return 403. When isPublic is true the API generates the read-only publicSlug share link (<slugified-name>-<6 base36 chars>); clients cannot send a slug. A genderId whose gender does not apply to tournaments (appliesToTournaments false, such as unspecified) returns 400 tournaments.gender_not_allowed. categoryTolerance (0 to 3, default 0) is the levels a player's category may differ from the tournament's or a profile slot's category in every registration eligibility check; outside 0..3 returns 400 tournaments.invalid_category_tolerance. teamMinMembers and teamMaxMembers (teams modality only, each optional) bound the members of a registered team: integers 1 to 50 with min not above max, else 400 tournaments.invalid_team_size; for any other modality they are stored as null. matchDurationMinutes (15 to 300, default 90) is the fixed duration of every match of the schedule; outside 15..300 returns 400 tournaments.invalid_match_duration. Plan limit: a tournament occupies every calendar month its dates touch; when, in any of them, the organization's other non-cancelled tournaments already reach its plan's maxTournamentsPerMonth (the initial plan allows 1), the create returns 409 tournaments.plan_month_limit. A tournament created as cancelled, an unlimited plan and a system administrator caller are never refused.")
            .Produces<TournamentResponse>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapPut("/{id:guid}", UpdateAsync)
            .WithName("UpdateAdminTournament")
            .WithSummary("Update a tournament")
            .WithDescription("The tournament keeps its organization. Unknown ids return 404; a tournament of an organization outside the caller's tenant returns 403 before validation. The first save with isPublic true generates the read-only publicSlug; it is never regenerated, so turning isPublic off and on again keeps the same share link. registrationsClosed and registrationsClosedAtUtc are read-only here: an update keeps them, and only POST /api/admin/tournaments/{id}/registrations/close and /reopen change them. A genderId whose gender does not apply to tournaments returns 400 tournaments.gender_not_allowed. categoryTolerance (0 to 3) replaces the stored tolerance; without it the stored one is kept; outside 0..3 returns 400 tournaments.invalid_category_tolerance. teamMinMembers and teamMaxMembers replace the stored team size of a teams tournament (null clears a bound; 1 to 50, min not above max, else 400 tournaments.invalid_team_size); for any other modality they are stored as null. matchDurationMinutes (15 to 300) replaces the stored match duration; without it the stored one is kept; outside 15..300 returns 400 tournaments.invalid_match_duration. Plan limit: an update that changes the dates, or un-cancels the tournament, returns 409 tournaments.plan_month_limit when a calendar month of its new dates already holds as many other non-cancelled tournaments of the organization as its plan's maxTournamentsPerMonth (the initial plan allows 1). An update that keeps the dates and the cancelled state, one that cancels the tournament, an unlimited plan and a system administrator caller are never refused.")
            .Produces<TournamentResponse>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapDelete("/{id:guid}", DeleteAsync)
            .WithName("DeleteAdminTournament")
            .WithSummary("Delete a tournament")
            .WithDescription("Unknown ids return 404; a tournament of an organization outside the caller's tenant returns 403 and is not deleted.")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);

        return app;
    }

    internal static async Task<IResult> GetAllAsync(
        [FromQuery] Guid organizationId,
        ISender sender,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetTournamentsQuery(organizationId), cancellationToken);
        return IsForbidden(result.Error)
            ? Forbidden(result.Error)
            : result.Match(items => (IResult)TypedResults.Ok(new TournamentListResponse(items)));
    }

    internal static async Task<IResult> GetByIdAsync(
        Guid id,
        ISender sender,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetTournamentByIdQuery(id), cancellationToken);
        return IsForbidden(result.Error)
            ? Forbidden(result.Error)
            : result.Match(item => (IResult)TypedResults.Ok(item));
    }

    internal static async Task<IResult> CreateAsync(
        [FromBody] CreateTournamentRequest body,
        ISender sender,
        CancellationToken cancellationToken)
    {
        var command = new CreateTournamentCommand(
            body.OrganizationId,
            body.Name,
            body.Key,
            body.ComplexId,
            body.SportId,
            body.CategoryId,
            body.GenderId,
            body.ModalityId,
            body.TournamentTypeId,
            body.RuleSetId,
            body.Status,
            body.StartDate,
            body.EndDate,
            body.RegistrationStartDate,
            body.RegistrationEndDate,
            body.MaxPairs,
            body.Description,
            body.Rules,
            body.ImageUrl,
            body.CoverImageUrl,
            body.RegistrationFeePerPair,
            body.PrizeMoney,
            body.PointsToAward,
            body.SumValue,
            body.Observations,
            body.IsActive,
            body.SelectedCourtIds ?? [],
            body.IsPublic,
            body.CategoryTolerance,
            body.TeamMinMembers,
            body.TeamMaxMembers,
            body.MatchDurationMinutes);

        var result = await sender.Send(command, cancellationToken);
        return IsForbidden(result.Error)
            ? Forbidden(result.Error)
            : result.Match(item => TypedResults.Created($"{RoutePrefix}/{item.Id}", item));
    }

    internal static async Task<IResult> UpdateAsync(
        Guid id,
        [FromBody] UpdateTournamentRequest body,
        ISender sender,
        CancellationToken cancellationToken)
    {
        var command = new UpdateTournamentCommand(
            id,
            body.Name,
            body.Key,
            body.ComplexId,
            body.SportId,
            body.CategoryId,
            body.GenderId,
            body.ModalityId,
            body.TournamentTypeId,
            body.RuleSetId,
            body.Status,
            body.StartDate,
            body.EndDate,
            body.RegistrationStartDate,
            body.RegistrationEndDate,
            body.MaxPairs,
            body.Description,
            body.Rules,
            body.ImageUrl,
            body.CoverImageUrl,
            body.RegistrationFeePerPair,
            body.PrizeMoney,
            body.PointsToAward,
            body.SumValue,
            body.Observations,
            body.IsActive,
            body.SelectedCourtIds ?? [],
            body.IsPublic,
            body.CategoryTolerance,
            body.TeamMinMembers,
            body.TeamMaxMembers,
            body.MatchDurationMinutes);

        var result = await sender.Send(command, cancellationToken);
        return IsForbidden(result.Error)
            ? Forbidden(result.Error)
            : result.Match(item => (IResult)TypedResults.Ok(item));
    }

    internal static async Task<IResult> DeleteAsync(
        Guid id,
        ISender sender,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(new DeleteTournamentCommand(id), cancellationToken);
        return IsForbidden(result.Error)
            ? Forbidden(result.Error)
            : result.Match(() => (IResult)TypedResults.NoContent());
    }

    internal static bool IsForbidden(Error error) => error == AdminTournamentErrors.Forbidden;

    /// <summary>
    /// The shared error mapper has no 403 type, so the tenant refusal is mapped here for every tournament endpoint
    /// (including the tournament draw endpoints).
    /// </summary>
    internal static IResult Forbidden(Error error) => TypedResults.Problem(
        title: "Forbidden",
        detail: error.MessageKey,
        statusCode: StatusCodes.Status403Forbidden,
        extensions: new Dictionary<string, object?> { ["code"] = error.Code });
}

/// <summary>
/// Body of POST /api/admin/tournaments. <c>IsPublic</c> shows the tournament in ZonarHub public sections and
/// makes the API generate its share-link slug; the slug itself is read-only and never accepted from clients.
/// <c>CategoryTolerance</c> (0 to 3) defaults to 0 when omitted. <c>TeamMinMembers</c> and <c>TeamMaxMembers</c> (1 to 50)
/// are the team size of a teams tournament; null for other modalities. <c>MatchDurationMinutes</c> (15 to 300) defaults to 90.
/// </summary>
public sealed record CreateTournamentRequest(
    Guid OrganizationId,
    string Name,
    string? Key,
    Guid? ComplexId,
    Guid SportId,
    Guid? CategoryId,
    Guid? GenderId,
    Guid? ModalityId,
    Guid? TournamentTypeId,
    Guid? RuleSetId,
    string? Status,
    DateOnly StartDate,
    DateOnly EndDate,
    DateOnly? RegistrationStartDate,
    DateOnly? RegistrationEndDate,
    int? MaxPairs,
    string? Description,
    string? Rules,
    string? ImageUrl,
    string? CoverImageUrl,
    decimal? RegistrationFeePerPair,
    decimal? PrizeMoney,
    int? PointsToAward,
    decimal? SumValue,
    string? Observations,
    bool IsActive,
    IReadOnlyList<Guid>? SelectedCourtIds,
    bool IsPublic = false,
    int? CategoryTolerance = null,
    int? TeamMinMembers = null,
    int? TeamMaxMembers = null,
    int? MatchDurationMinutes = null);

/// <summary>
/// Body of PUT /api/admin/tournaments/{id}. <c>IsPublic</c> toggles public visibility; an existing share-link
/// slug is kept when it is turned off and reused when it is turned on again. <c>CategoryTolerance</c> (0 to 3) keeps the
/// stored tolerance when omitted. <c>TeamMinMembers</c> and <c>TeamMaxMembers</c> replace the team size of a teams
/// tournament (null clears a bound). <c>MatchDurationMinutes</c> (15 to 300) keeps the stored duration when omitted.
/// </summary>
public sealed record UpdateTournamentRequest(
    string Name,
    string? Key,
    Guid? ComplexId,
    Guid SportId,
    Guid? CategoryId,
    Guid? GenderId,
    Guid? ModalityId,
    Guid? TournamentTypeId,
    Guid? RuleSetId,
    string? Status,
    DateOnly StartDate,
    DateOnly EndDate,
    DateOnly? RegistrationStartDate,
    DateOnly? RegistrationEndDate,
    int? MaxPairs,
    string? Description,
    string? Rules,
    string? ImageUrl,
    string? CoverImageUrl,
    decimal? RegistrationFeePerPair,
    decimal? PrizeMoney,
    int? PointsToAward,
    decimal? SumValue,
    string? Observations,
    bool IsActive,
    IReadOnlyList<Guid>? SelectedCourtIds,
    bool IsPublic = false,
    int? CategoryTolerance = null,
    int? TeamMinMembers = null,
    int? TeamMaxMembers = null,
    int? MatchDurationMinutes = null);
