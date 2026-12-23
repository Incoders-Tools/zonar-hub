using MediatR;
using Microsoft.AspNetCore.Mvc;
using ZonarHub.ApiService.Endpoints.Admin.Circuit.Tournaments;
using ZonarHub.ApiService.Endpoints.Common;
using ZonarHub.Application.Features.Courts.Create;
using ZonarHub.Application.Features.Courts.Delete;
using ZonarHub.Application.Features.Courts.GetAll;
using ZonarHub.Application.Features.Courts.GetById;
using ZonarHub.Application.Features.Courts.GetByComplexId;
using ZonarHub.Application.Features.Courts.Update;
using ZonarHub.Domain.Common;

namespace ZonarHub.ApiService.Endpoints.Admin.Catalog.Courts;

public static class CourtsEndpointsExtensions
{
    private const string Tag = "Admin.Courts";
    private const string RoutePrefix = "/api/admin/courts";

    public static IEndpointRouteBuilder MapCourtsEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup(RoutePrefix)
            .WithTags(Tag)
            .RequireAuthorization("AdminOrAbove");

        group.MapGet("/", GetAllAsync)
            .WithName("GetAllCourts")
            .WithSummary("Get all courts")
            .WithDescription("Returns all courts across all complexes. Only system administrators may list them; any other caller is refused with 403.")
            .Produces<IReadOnlyList<CourtDto>>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        group.MapGet("/{id:guid}", GetByIdAsync)
            .WithName("GetCourtById")
            .WithSummary("Get court by ID")
            .WithDescription("A court belongs to the organization of its complex; a court outside the caller's tenant is refused with 403. System administrators may read any court.")
            .Produces<CourtDto>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        group.MapGet("/complex/{complexId:guid}", GetByComplexIdAsync)
            .WithName("GetCourtsByComplexId")
            .WithSummary("Get courts by complex ID")
            .WithDescription("Returns all courts for a specific complex. An unknown complex is 404; a complex outside the caller's tenant is refused with 403. System administrators may read any complex.")
            .Produces<IReadOnlyList<CourtDto>>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        group.MapPost("/", CreateAsync)
            .WithName("CreateCourt")
            .WithSummary("Create a new court")
            .WithDescription("Creates a court in a complex. An unknown complex is 404; a complex outside the caller's tenant is refused with 403.")
            .Produces<Guid>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        group.MapPut("/{id:guid}", UpdateAsync)
            .WithName("UpdateCourt")
            .WithSummary("Update a court")
            .WithDescription("A court outside the caller's tenant is refused with 403; system administrators may update any court.")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        group.MapDelete("/{id:guid}", DeleteAsync)
            .WithName("DeleteCourt")
            .WithSummary("Delete a court")
            .WithDescription("A court outside the caller's tenant is refused with 403; system administrators may delete any court.")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        return app;
    }

    internal static async Task<IResult> GetAllAsync(
        ISender sender,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetAllCourtsQuery(), cancellationToken);
        return ToResult(result, courts => TypedResults.Ok(courts));
    }

    internal static async Task<IResult> GetByIdAsync(
        Guid id,
        ISender sender,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetCourtByIdQuery(id), cancellationToken);
        return ToResult(result, court => TypedResults.Ok(court));
    }

    internal static async Task<IResult> GetByComplexIdAsync(
        Guid complexId,
        ISender sender,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetCourtsByComplexIdQuery(complexId), cancellationToken);
        return ToResult(result, courts => TypedResults.Ok(courts));
    }

    internal static async Task<IResult> CreateAsync(
        [FromBody] CreateCourtRequest body,
        ISender sender,
        CancellationToken cancellationToken)
    {
        var command = new CreateCourtCommand(body.ComplexId, body.Name);
        var result = await sender.Send(command, cancellationToken);
        return ToResult(result, id => TypedResults.Created($"{RoutePrefix}/{id}", id));
    }

    internal static async Task<IResult> UpdateAsync(
        Guid id,
        [FromBody] UpdateCourtRequest body,
        ISender sender,
        CancellationToken cancellationToken)
    {
        var command = new UpdateCourtCommand(id, body.Name, body.IsActive);
        var result = await sender.Send(command, cancellationToken);
        return ToResult(result);
    }

    internal static async Task<IResult> DeleteAsync(
        Guid id,
        ISender sender,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(new DeleteCourtCommand(id), cancellationToken);
        return ToResult(result);
    }

    /// <summary>The organization refusal shares the 403 problem of the tournament endpoints.</summary>
    private static IResult ToResult<TValue>(Result<TValue> result, Func<TValue, IResult> onSuccess) =>
        result.IsFailure && AdminTournamentsEndpointsExtensions.IsForbidden(result.Error)
            ? AdminTournamentsEndpointsExtensions.Forbidden(result.Error)
            : result.Match(onSuccess);

    /// <summary>Maps a write without a body: 204 on success, the shared 403 problem or the error problem otherwise.</summary>
    private static IResult ToResult(Result result) =>
        result.IsFailure && AdminTournamentsEndpointsExtensions.IsForbidden(result.Error)
            ? AdminTournamentsEndpointsExtensions.Forbidden(result.Error)
            : result.Match(() => (IResult)TypedResults.NoContent());
}

public sealed record CreateCourtRequest(Guid ComplexId, string Name);

public sealed record UpdateCourtRequest(string Name, bool IsActive);
