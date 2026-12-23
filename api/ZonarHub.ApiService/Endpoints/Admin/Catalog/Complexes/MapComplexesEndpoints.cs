using MediatR;
using Microsoft.AspNetCore.Mvc;
using ZonarHub.ApiService.Endpoints.Admin.Circuit.Tournaments;
using ZonarHub.ApiService.Endpoints.Common;
using ZonarHub.Application.Features.Complexes;
using ZonarHub.Application.Features.Complexes.Create;
using ZonarHub.Application.Features.Complexes.Delete;
using ZonarHub.Application.Features.Complexes.GetAll;
using ZonarHub.Application.Features.Complexes.Update;
using ZonarHub.Application.Features.Complexes.SaveWithCourts;
using ZonarHub.Application.Abstractions;
using ZonarHub.Domain.Common;

namespace ZonarHub.ApiService.Endpoints.Admin.Catalog.Complexes;

public static class ComplexesEndpointsExtensions
{
    private const string Tag = "Admin.Complexes";
    private const string RoutePrefix = "/api/admin/complexes";

    public static IEndpointRouteBuilder MapComplexesEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup(RoutePrefix)
            .WithTags(Tag)
            .RequireAuthorization("AdminOrAbove");

        group.MapPost("/save", SaveAsync)
            .WithName("SaveComplexWithCourts")
            .WithSummary("Save a complex and courts atomically")
            .WithDescription("Creates or updates a complex and supplied courts in one transaction; omitted courts remain unchanged, explicit deleted court IDs are removed. Requires an active administrator authorized for the organization.")
            .Produces<SavedComplexWithCourtsData>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        group.MapGet("/", ListAsync)
            .WithName("ListComplexes")
            .WithSummary("List complexes for an organization")
            .WithDescription("Returns all complexes belonging to the given organization. Requires an administrator of the organization's tenant or a system administrator; any other organization is refused with 403.")
            .Produces<IReadOnlyList<ComplexResponse>>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        group.MapPost("/", CreateAsync)
            .WithName("CreateComplex")
            .WithSummary("Create a new complex/venue")
            .WithDescription("Creates a new complex associated to the specified organization. Requires an administrator of the organization's tenant or a system administrator; any other organization is refused with 403.")
            .Produces<ComplexResponse>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        group.MapPut("/{id:guid}", UpdateAsync)
            .WithName("UpdateComplex")
            .WithSummary("Update a complex/venue")
            .WithDescription("Updates a complex. A complex of an organization outside the caller's tenant is refused with 403; system administrators may update any complex.")
            .Produces<ComplexResponse>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        group.MapDelete("/{id:guid}", DeleteAsync)
            .WithName("DeleteComplex")
            .WithSummary("Delete a complex/venue")
            .WithDescription("Deletes a complex. A complex of an organization outside the caller's tenant is refused with 403; system administrators may delete any complex.")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        return app;
    }

    private static async Task<IResult> SaveAsync(
        SaveComplexWithCourtsCommand body, IMediator mediator, CancellationToken ct)
    {
        var result = await mediator.Send(body, ct);
        return result.IsSuccess ? Results.Ok(result.Value) : result.Error.Code == "complexes.aggregate_forbidden" ? Results.Forbid() : result.Error.ToProblem();
    }

    internal static async Task<IResult> ListAsync(
        [AsParameters] ListComplexesRequest req,
        IMediator mediator,
        CancellationToken ct)
    {
        if (req.OrganizationId == Guid.Empty)
            return Results.BadRequest("organizationId is required.");

        var result = await mediator.Send(new GetComplexesQuery(req.OrganizationId), ct);
        return result.IsSuccess
            ? Results.Ok(result.Value)
            : Failure(result.Error);
    }

    internal static async Task<IResult> CreateAsync(
        CreateComplexRequest body,
        IMediator mediator,
        CancellationToken ct)
    {
        var command = new CreateComplexCommand(
            body.OrganizationId, body.Name, body.Key, body.Address, body.Location,
            body.Description, body.SortOrder, body.Preponderance,
            body.LogoImagePath, body.CoverImagePath, body.LayoutDiagramPath);
        var result = await mediator.Send(command, ct);
        return result.IsSuccess
            ? Results.Created($"{RoutePrefix}/{result.Value.Id}", result.Value)
            : Failure(result.Error);
    }

    internal static async Task<IResult> UpdateAsync(
        Guid id,
        [FromBody] UpdateComplexRequest body,
        IMediator mediator,
        CancellationToken ct)
    {
        var command = new UpdateComplexCommand(
            id, body.Name, body.Key, body.Address, body.Location,
            body.Description, body.SortOrder, body.Preponderance,
            body.LogoImagePath, body.CoverImagePath, body.LayoutDiagramPath, body.IsActive);
        var result = await mediator.Send(command, ct);
        return result.IsSuccess
            ? Results.Ok(result.Value)
            : Failure(result.Error);
    }

    internal static async Task<IResult> DeleteAsync(
        Guid id,
        IMediator mediator,
        CancellationToken ct)
    {
        var result = await mediator.Send(new DeleteComplexCommand(id), ct);
        return result.IsSuccess
            ? Results.NoContent()
            : Failure(result.Error);
    }

    /// <summary>The organization refusal shares the 403 problem of the tournament endpoints.</summary>
    private static IResult Failure(Error error) =>
        AdminTournamentsEndpointsExtensions.IsForbidden(error)
            ? AdminTournamentsEndpointsExtensions.Forbidden(error)
            : error.ToProblem();
}

internal sealed record ListComplexesRequest([FromQuery] Guid OrganizationId);

internal sealed record CreateComplexRequest(
    Guid OrganizationId,
    string Name,
    string? Key,
    string Address,
    string? Location,
    string? Description,
    int SortOrder,
    int Preponderance,
    string? LogoImagePath,
    string? CoverImagePath,
    string? LayoutDiagramPath);

internal sealed record UpdateComplexRequest(
    string Name,
    string? Key,
    string Address,
    string? Location,
    string? Description,
    int SortOrder,
    int Preponderance,
    string? LogoImagePath,
    string? CoverImagePath,
    string? LayoutDiagramPath,
    bool IsActive);
