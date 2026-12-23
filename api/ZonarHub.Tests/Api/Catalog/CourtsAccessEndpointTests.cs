using Microsoft.AspNetCore.Http;
using ZonarHub.ApiService.Endpoints.Admin.Catalog.Courts;
using ZonarHub.Application.Features.Courts.GetAll;
using ZonarHub.Domain.Complexes;
using ZonarHub.Domain.Courts;
using ZonarHub.Tests.Application.Complexes;
using static ZonarHub.Tests.Api.Catalog.CatalogAccess;

namespace ZonarHub.Tests.Api.Catalog;

/// <summary>
/// A court belongs to the organization of its complex: every courts endpoint resolves that organization first and
/// applies the tournament organization rule; listing every court is reserved to system administrators.
/// </summary>
public class CourtsAccessEndpointTests
{
    [Theory]
    [InlineData(CatalogCaller.ForeignAdmin)]
    [InlineData(CatalogCaller.SameTenantAdmin)]
    public async Task GetAll_TenantAdmin_IsForbidden(CatalogCaller caller)
    {
        var (h, organization) = await ArrangeAsync(caller);
        await h.SeedCourtAsync(await h.SeedComplexAsync(organization));

        var result = await CourtsEndpointsExtensions.GetAllAsync(Mediator(h), CancellationToken.None);

        AssertForbidden(result);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task GetAll_UnauthenticatedOrUnknownCaller_IsForbidden(bool signedInAsUnknownUser)
    {
        var h = new ComplexesTestHarness();
        await h.SeedCourtAsync(await h.SeedComplexAsync(await h.SeedOrganizationAsync(Guid.NewGuid())));
        if (signedInAsUnknownUser)
        {
            h.Users.CurrentUser.Authenticate(Guid.NewGuid(), "ghost@zonarhub.dev");
        }

        var result = await CourtsEndpointsExtensions.GetAllAsync(Mediator(h), CancellationToken.None);

        AssertForbidden(result);
    }

    [Fact]
    public async Task GetAll_SystemAdmin_ReturnsEveryCourt()
    {
        var (h, organization) = await ArrangeAsync(CatalogCaller.SystemAdmin);
        var court = await h.SeedCourtAsync(await h.SeedComplexAsync(organization));

        var result = await CourtsEndpointsExtensions.GetAllAsync(Mediator(h), CancellationToken.None);

        Assert.Equal(StatusCodes.Status200OK, StatusOf(result));
        Assert.Equal(court.Id.Value, Assert.Single(ValueOf<IReadOnlyList<CourtDto>>(result)).Id);
    }

    [Fact]
    public async Task GetById_ForeignAdmin_IsForbidden()
    {
        var (h, organization) = await ArrangeAsync(CatalogCaller.ForeignAdmin);
        var court = await h.SeedCourtAsync(await h.SeedComplexAsync(organization));

        var result = await CourtsEndpointsExtensions.GetByIdAsync(court.Id.Value, Mediator(h), CancellationToken.None);

        AssertForbidden(result);
    }

    [Theory]
    [InlineData(CatalogCaller.SameTenantAdmin)]
    [InlineData(CatalogCaller.SystemAdmin)]
    public async Task GetById_AllowedCaller_ReturnsTheCourt(CatalogCaller caller)
    {
        var (h, organization) = await ArrangeAsync(caller);
        var court = await h.SeedCourtAsync(await h.SeedComplexAsync(organization));

        var result = await CourtsEndpointsExtensions.GetByIdAsync(court.Id.Value, Mediator(h), CancellationToken.None);

        Assert.Equal(StatusCodes.Status200OK, StatusOf(result));
        Assert.Equal(court.Id.Value, ValueOf<CourtDto>(result).Id);
    }

    [Fact]
    public async Task GetById_UnknownCourt_IsNotFound()
    {
        var (h, _) = await ArrangeAsync(CatalogCaller.SystemAdmin);

        var result = await CourtsEndpointsExtensions.GetByIdAsync(Guid.NewGuid(), Mediator(h), CancellationToken.None);

        AssertNotFound(result, CourtErrors.NotFound.Code);
    }

    [Fact]
    public async Task GetById_CourtWhoseComplexIsGone_IsNotFound()
    {
        var (h, _) = await ArrangeAsync(CatalogCaller.SystemAdmin);
        var court = Court.Create(CourtId.New(), ComplexId.New(), "Orphan", ComplexesTestHarness.DefaultNow).Value;
        await h.Courts.AddAsync(court);

        var result = await CourtsEndpointsExtensions.GetByIdAsync(court.Id.Value, Mediator(h), CancellationToken.None);

        AssertNotFound(result, CourtErrors.NotFound.Code);
    }

    [Fact]
    public async Task GetByComplexId_ForeignAdmin_IsForbidden()
    {
        var (h, organization) = await ArrangeAsync(CatalogCaller.ForeignAdmin);
        var complex = await h.SeedComplexAsync(organization);
        await h.SeedCourtAsync(complex);

        var result = await CourtsEndpointsExtensions.GetByComplexIdAsync(complex.Id.Value, Mediator(h), CancellationToken.None);

        AssertForbidden(result);
    }

    [Theory]
    [InlineData(CatalogCaller.SameTenantAdmin)]
    [InlineData(CatalogCaller.SystemAdmin)]
    public async Task GetByComplexId_AllowedCaller_ReturnsTheComplexCourts(CatalogCaller caller)
    {
        var (h, organization) = await ArrangeAsync(caller);
        var complex = await h.SeedComplexAsync(organization);
        var court = await h.SeedCourtAsync(complex);

        var result = await CourtsEndpointsExtensions.GetByComplexIdAsync(complex.Id.Value, Mediator(h), CancellationToken.None);

        Assert.Equal(StatusCodes.Status200OK, StatusOf(result));
        Assert.Equal(court.Id.Value, Assert.Single(ValueOf<IReadOnlyList<CourtDto>>(result)).Id);
    }

    [Fact]
    public async Task GetByComplexId_UnknownComplex_IsNotFound()
    {
        var (h, _) = await ArrangeAsync(CatalogCaller.SystemAdmin);

        var result = await CourtsEndpointsExtensions.GetByComplexIdAsync(Guid.NewGuid(), Mediator(h), CancellationToken.None);

        AssertNotFound(result, ComplexErrors.NotFound.Code);
    }

    [Fact]
    public async Task Create_ForeignAdmin_IsForbiddenAndAddsNothing()
    {
        var (h, organization) = await ArrangeAsync(CatalogCaller.ForeignAdmin);
        var complex = await h.SeedComplexAsync(organization);

        var result = await CourtsEndpointsExtensions.CreateAsync(
            new CreateCourtRequest(complex.Id.Value, "Court 9"), Mediator(h), CancellationToken.None);

        AssertForbidden(result);
        Assert.Empty(await h.Courts.ListByComplexIdAsync(complex.Id));
        Assert.Equal(0, h.UnitOfWork.SaveCount);
    }

    [Theory]
    [InlineData(CatalogCaller.SameTenantAdmin)]
    [InlineData(CatalogCaller.SystemAdmin)]
    public async Task Create_AllowedCaller_ReturnsCreated(CatalogCaller caller)
    {
        var (h, organization) = await ArrangeAsync(caller);
        var complex = await h.SeedComplexAsync(organization);

        var result = await CourtsEndpointsExtensions.CreateAsync(
            new CreateCourtRequest(complex.Id.Value, "Court 9"), Mediator(h), CancellationToken.None);

        Assert.Equal(StatusCodes.Status201Created, StatusOf(result));
        Assert.Equal(ValueOf<Guid>(result), Assert.Single(await h.Courts.ListByComplexIdAsync(complex.Id)).Id.Value);
    }

    [Fact]
    public async Task Create_UnknownComplex_IsNotFound()
    {
        var (h, _) = await ArrangeAsync(CatalogCaller.SystemAdmin);

        var result = await CourtsEndpointsExtensions.CreateAsync(
            new CreateCourtRequest(Guid.NewGuid(), "Court 9"), Mediator(h), CancellationToken.None);

        AssertNotFound(result, ComplexErrors.NotFound.Code);
    }

    [Fact]
    public async Task Update_ForeignAdmin_IsForbiddenAndLeavesTheCourt()
    {
        var (h, organization) = await ArrangeAsync(CatalogCaller.ForeignAdmin);
        var court = await h.SeedCourtAsync(await h.SeedComplexAsync(organization), "Original");

        var result = await CourtsEndpointsExtensions.UpdateAsync(
            court.Id.Value, new UpdateCourtRequest("Renamed", false), Mediator(h), CancellationToken.None);

        AssertForbidden(result);
        var stored = (await h.Courts.GetByIdAsync(court.Id))!;
        Assert.Equal("Original", stored.Name);
        Assert.True(stored.IsActive);
    }

    [Theory]
    [InlineData(CatalogCaller.SameTenantAdmin)]
    [InlineData(CatalogCaller.SystemAdmin)]
    public async Task Update_AllowedCaller_ReturnsNoContent(CatalogCaller caller)
    {
        var (h, organization) = await ArrangeAsync(caller);
        var court = await h.SeedCourtAsync(await h.SeedComplexAsync(organization), "Original");

        var result = await CourtsEndpointsExtensions.UpdateAsync(
            court.Id.Value, new UpdateCourtRequest("Renamed", false), Mediator(h), CancellationToken.None);

        Assert.Equal(StatusCodes.Status204NoContent, StatusOf(result));
        Assert.Equal("Renamed", (await h.Courts.GetByIdAsync(court.Id))!.Name);
    }

    [Fact]
    public async Task Delete_ForeignAdmin_IsForbiddenAndKeepsTheCourt()
    {
        var (h, organization) = await ArrangeAsync(CatalogCaller.ForeignAdmin);
        var court = await h.SeedCourtAsync(await h.SeedComplexAsync(organization));

        var result = await CourtsEndpointsExtensions.DeleteAsync(court.Id.Value, Mediator(h), CancellationToken.None);

        AssertForbidden(result);
        Assert.NotNull(await h.Courts.GetByIdAsync(court.Id));
    }

    [Theory]
    [InlineData(CatalogCaller.SameTenantAdmin)]
    [InlineData(CatalogCaller.SystemAdmin)]
    public async Task Delete_AllowedCaller_ReturnsNoContent(CatalogCaller caller)
    {
        var (h, organization) = await ArrangeAsync(caller);
        var court = await h.SeedCourtAsync(await h.SeedComplexAsync(organization));

        var result = await CourtsEndpointsExtensions.DeleteAsync(court.Id.Value, Mediator(h), CancellationToken.None);

        Assert.Equal(StatusCodes.Status204NoContent, StatusOf(result));
        Assert.Null(await h.Courts.GetByIdAsync(court.Id));
    }
}
