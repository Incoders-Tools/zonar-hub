using Microsoft.AspNetCore.Http;
using ZonarHub.ApiService.Endpoints.Admin.Catalog.Complexes;
using ZonarHub.Application.Features.Complexes;
using ZonarHub.Domain.Complexes;
using static ZonarHub.Tests.Api.Catalog.CatalogAccess;

namespace ZonarHub.Tests.Api.Catalog;

/// <summary>
/// The complexes endpoints apply the tournament organization rule: administrators reach only their tenant's
/// organizations, system administrators any organization, and a refusal is the shared 403 problem.
/// </summary>
public class ComplexesAccessEndpointTests
{
    [Fact]
    public async Task List_ForeignAdmin_IsForbidden()
    {
        var (h, organization) = await ArrangeAsync(CatalogCaller.ForeignAdmin);
        await h.SeedComplexAsync(organization);

        var result = await ComplexesEndpointsExtensions.ListAsync(
            new ListComplexesRequest(organization.Id.Value), Mediator(h), CancellationToken.None);

        AssertForbidden(result);
    }

    [Theory]
    [InlineData(CatalogCaller.SameTenantAdmin)]
    [InlineData(CatalogCaller.SystemAdmin)]
    public async Task List_AllowedCaller_ReturnsTheOrganizationsComplexes(CatalogCaller caller)
    {
        var (h, organization) = await ArrangeAsync(caller);
        var complex = await h.SeedComplexAsync(organization);

        var result = await ComplexesEndpointsExtensions.ListAsync(
            new ListComplexesRequest(organization.Id.Value), Mediator(h), CancellationToken.None);

        Assert.Equal(StatusCodes.Status200OK, StatusOf(result));
        Assert.Equal(complex.Id.Value, Assert.Single(ValueOf<IReadOnlyList<ComplexResponse>>(result)).Id);
    }

    [Fact]
    public async Task Create_ForeignAdmin_IsForbiddenAndAddsNothing()
    {
        var (h, organization) = await ArrangeAsync(CatalogCaller.ForeignAdmin);

        var result = await ComplexesEndpointsExtensions.CreateAsync(
            CreateRequest(organization.Id.Value), Mediator(h), CancellationToken.None);

        AssertForbidden(result);
        Assert.Empty(await h.Complexes.ListByOrganizationAsync(organization.Id));
        Assert.Equal(0, h.UnitOfWork.SaveCount);
    }

    [Theory]
    [InlineData(CatalogCaller.SameTenantAdmin)]
    [InlineData(CatalogCaller.SystemAdmin)]
    public async Task Create_AllowedCaller_ReturnsCreated(CatalogCaller caller)
    {
        var (h, organization) = await ArrangeAsync(caller);

        var result = await ComplexesEndpointsExtensions.CreateAsync(
            CreateRequest(organization.Id.Value), Mediator(h), CancellationToken.None);

        Assert.Equal(StatusCodes.Status201Created, StatusOf(result));
        var created = ValueOf<ComplexResponse>(result);
        Assert.Equal(organization.Id.Value, created.OrganizationId);
        Assert.Equal(created.Id, Assert.Single(await h.Complexes.ListByOrganizationAsync(organization.Id)).Id.Value);
    }

    [Fact]
    public async Task Update_ForeignAdmin_IsForbiddenAndLeavesTheComplex()
    {
        var (h, organization) = await ArrangeAsync(CatalogCaller.ForeignAdmin);
        var complex = await h.SeedComplexAsync(organization, "Original");

        var result = await ComplexesEndpointsExtensions.UpdateAsync(
            complex.Id.Value, UpdateRequest(), Mediator(h), CancellationToken.None);

        AssertForbidden(result);
        Assert.Equal("Original", (await h.Complexes.GetByIdAsync(complex.Id))!.Name);
    }

    [Theory]
    [InlineData(CatalogCaller.SameTenantAdmin)]
    [InlineData(CatalogCaller.SystemAdmin)]
    public async Task Update_AllowedCaller_ReturnsTheUpdatedComplex(CatalogCaller caller)
    {
        var (h, organization) = await ArrangeAsync(caller);
        var complex = await h.SeedComplexAsync(organization, "Original");

        var result = await ComplexesEndpointsExtensions.UpdateAsync(
            complex.Id.Value, UpdateRequest(), Mediator(h), CancellationToken.None);

        Assert.Equal(StatusCodes.Status200OK, StatusOf(result));
        Assert.Equal("Renamed", ValueOf<ComplexResponse>(result).Name);
        Assert.Equal("Renamed", (await h.Complexes.GetByIdAsync(complex.Id))!.Name);
    }

    [Fact]
    public async Task Update_UnknownComplex_IsNotFound()
    {
        var (h, _) = await ArrangeAsync(CatalogCaller.SystemAdmin);

        var result = await ComplexesEndpointsExtensions.UpdateAsync(
            Guid.NewGuid(), UpdateRequest(), Mediator(h), CancellationToken.None);

        AssertNotFound(result, ComplexErrors.NotFound.Code);
    }

    [Fact]
    public async Task Delete_ForeignAdmin_IsForbiddenAndKeepsTheComplex()
    {
        var (h, organization) = await ArrangeAsync(CatalogCaller.ForeignAdmin);
        var complex = await h.SeedComplexAsync(organization);

        var result = await ComplexesEndpointsExtensions.DeleteAsync(complex.Id.Value, Mediator(h), CancellationToken.None);

        AssertForbidden(result);
        Assert.NotNull(await h.Complexes.GetByIdAsync(complex.Id));
    }

    [Theory]
    [InlineData(CatalogCaller.SameTenantAdmin)]
    [InlineData(CatalogCaller.SystemAdmin)]
    public async Task Delete_AllowedCaller_ReturnsNoContent(CatalogCaller caller)
    {
        var (h, organization) = await ArrangeAsync(caller);
        var complex = await h.SeedComplexAsync(organization);

        var result = await ComplexesEndpointsExtensions.DeleteAsync(complex.Id.Value, Mediator(h), CancellationToken.None);

        Assert.Equal(StatusCodes.Status204NoContent, StatusOf(result));
        Assert.Null(await h.Complexes.GetByIdAsync(complex.Id));
    }

    [Fact]
    public async Task Delete_UnknownComplex_IsNotFound()
    {
        var (h, _) = await ArrangeAsync(CatalogCaller.SystemAdmin);

        var result = await ComplexesEndpointsExtensions.DeleteAsync(Guid.NewGuid(), Mediator(h), CancellationToken.None);

        AssertNotFound(result, ComplexErrors.NotFound.Code);
    }

    private static CreateComplexRequest CreateRequest(Guid organizationId) =>
        new(organizationId, "New Venue", null, "Address", null, null, 0, 0, null, null, null);

    private static UpdateComplexRequest UpdateRequest() =>
        new("Renamed", null, "New address", null, null, 0, 0, null, null, null, true);
}
