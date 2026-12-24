using Microsoft.AspNetCore.Mvc;
using ZonarHub.Application.Abstractions;

namespace ZonarHub.ApiService.Endpoints.Admin.Catalog.Genders;

public static class CatalogGendersEndpointsExtensions
{
    private const string Tag = "Catalog.Genders";
    private const string RoutePrefix = "/api/catalog/genders";

    public static IEndpointRouteBuilder MapCatalogGendersEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup(RoutePrefix)
            .WithTags(Tag)
            .RequireAuthorization();

        group.MapGet("/", GetAllAsync)
            .AllowAnonymous()
            .WithName("GetAllGenders")
            .WithSummary("Get all genders")
            .WithDescription("Returns all genders of the catalog ordered by sortOrder. appliesToPlayers says whether a player may have the gender and appliesToTournaments whether a tournament may require it: the seeded mixed applies only to tournaments and unspecified only to players.")
            .Produces<IReadOnlyList<GenderResponse>>(StatusCodes.Status200OK);

        group.MapGet("/{id:guid}", GetByIdAsync)
            .AllowAnonymous()
            .WithName("GetGenderById")
            .WithSummary("Get gender by ID")
            .Produces<GenderResponse>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPost("/", CreateAsync)
            .WithName("CreateGender")
            .WithSummary("Create a new gender")
            .WithDescription("appliesToPlayers and appliesToTournaments default to true when the body omits them.")
            .Produces<GenderResponse>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized);

        group.MapPut("/{id:guid}", UpdateAsync)
            .WithName("UpdateGender")
            .WithSummary("Update a gender")
            .WithDescription("Replaces every field; appliesToPlayers and appliesToTournaments default to true when the body omits them.")
            .Produces<GenderResponse>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status401Unauthorized);

        group.MapDelete("/{id:guid}", DeleteAsync)
            .WithName("DeleteGender")
            .WithSummary("Delete a gender")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status401Unauthorized);

        return app;
    }

    internal static async Task<IResult> GetAllAsync(
        IGenderRepository repo,
        CancellationToken ct)
    {
        var items = await repo.GetAllAsync(ct);
        return Results.Ok(items.Select(ToResponse).ToList());
    }

    internal static async Task<IResult> GetByIdAsync(
        Guid id,
        IGenderRepository repo,
        CancellationToken ct)
    {
        var item = await repo.GetByIdAsync(id, ct);
        return item is null ? Results.NotFound() : Results.Ok(ToResponse(item));
    }

    internal static async Task<IResult> CreateAsync(
        [FromBody] GenderWriteRequest body,
        IGenderRepository repo,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(body.Name))
            return Results.BadRequest("Name is required.");
        if (string.IsNullOrWhiteSpace(body.Key))
            return Results.BadRequest("Key is required.");

        var now = DateTime.UtcNow;
        var dto = new GenderDto(
            Guid.NewGuid(), body.Name, body.Key, body.IsActive, body.SortOrder, now, now, body.AppliesToPlayers, body.AppliesToTournaments);
        var created = await repo.AddAsync(dto, ct);
        return Results.Created($"{RoutePrefix}/{created.Id}", ToResponse(created));
    }

    internal static async Task<IResult> UpdateAsync(
        Guid id,
        [FromBody] GenderWriteRequest body,
        IGenderRepository repo,
        CancellationToken ct)
    {
        var existing = await repo.GetByIdAsync(id, ct);
        if (existing is null)
            return Results.NotFound();

        var dto = new GenderDto(
            id, body.Name, body.Key, body.IsActive, body.SortOrder, existing.CreatedAtUtc, DateTime.UtcNow,
            body.AppliesToPlayers, body.AppliesToTournaments);
        var updated = await repo.UpdateAsync(id, dto, ct);
        return updated is null ? Results.NotFound() : Results.Ok(ToResponse(updated));
    }

    internal static async Task<IResult> DeleteAsync(
        Guid id,
        IGenderRepository repo,
        CancellationToken ct)
    {
        var deleted = await repo.DeleteAsync(id, ct);
        return deleted ? Results.NoContent() : Results.NotFound();
    }

    private static GenderResponse ToResponse(GenderDto dto) => new(
        dto.Id, dto.Name, dto.Key, dto.IsActive, dto.SortOrder,
        dto.CreatedAtUtc, dto.UpdatedAtUtc, dto.AppliesToPlayers, dto.AppliesToTournaments);
}

/// <summary>A gender of the catalog.</summary>
/// <param name="AppliesToPlayers">Players may have this gender; player forms list only these.</param>
/// <param name="AppliesToTournaments">Tournaments may require this gender; tournament forms list only these.</param>
internal sealed record GenderResponse(
    Guid Id,
    string Name,
    string Key,
    bool IsActive,
    int SortOrder,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    bool AppliesToPlayers,
    bool AppliesToTournaments);

/// <summary>Body of the gender create and update endpoints; both scopes default to true when omitted.</summary>
internal sealed record GenderWriteRequest(
    string Name,
    string Key,
    bool IsActive,
    int SortOrder,
    bool AppliesToPlayers = true,
    bool AppliesToTournaments = true);
