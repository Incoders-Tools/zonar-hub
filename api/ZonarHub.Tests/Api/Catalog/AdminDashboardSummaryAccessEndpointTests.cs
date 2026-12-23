using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using ZonarHub.ApiService.Endpoints.Admin.Dashboard;
using ZonarHub.Application.Features.AdminDashboard;
using ZonarHub.Application.Features.AdminDashboard.GetSummary;
using ZonarHub.Domain.Users;
using ZonarHub.Tests.Application.AdminDashboard;
using static ZonarHub.Tests.Api.Catalog.CatalogAccess;

namespace ZonarHub.Tests.Api.Catalog;

/// <summary>The dashboard summary applies the tournament organization rule to the requested organization.</summary>
public class AdminDashboardSummaryAccessEndpointTests
{
    private static readonly DateTime Now = new(2026, 6, 5, 10, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task Summary_ForeignAdmin_IsForbidden()
    {
        var h = new AdminDashboardSummaryTestHarness(Now);
        var organization = await h.SeedOrganizationAsync(Guid.NewGuid(), "Org A");
        await h.SeedComplexAsync(organization, "A1");
        await h.AuthenticateAsync(UserRole.Admin, Guid.NewGuid());

        var result = await AdminDashboardEndpointsExtensions.GetSummaryAsync(
            organization.Id.Value, Sender(h), CancellationToken.None);

        AssertForbidden(result);
    }

    [Theory]
    [InlineData(CatalogCaller.SameTenantAdmin)]
    [InlineData(CatalogCaller.SystemAdmin)]
    public async Task Summary_AllowedCaller_ReturnsTheOrganizationsMetrics(CatalogCaller caller)
    {
        var h = new AdminDashboardSummaryTestHarness(Now);
        var tenant = Guid.NewGuid();
        var organization = await h.SeedOrganizationAsync(tenant, "Org A");
        await h.SeedComplexAsync(organization, "A1");
        await h.AuthenticateAsync(
            caller == CatalogCaller.SystemAdmin ? UserRole.SystemAdmin : UserRole.Admin,
            caller == CatalogCaller.SystemAdmin ? null : tenant);

        var result = await AdminDashboardEndpointsExtensions.GetSummaryAsync(
            organization.Id.Value, Sender(h), CancellationToken.None);

        var summary = Assert.IsType<Ok<AdminDashboardSummaryResponse>>(result).Value!;
        Assert.Equal(organization.Id.Value, summary.OrganizationId);
        Assert.Equal(1, summary.ComplexCount);
    }

    [Fact]
    public async Task Summary_UnknownOrganization_IsNotFound()
    {
        var h = new AdminDashboardSummaryTestHarness(Now);
        await h.AuthenticateAsync(UserRole.SystemAdmin, tenantId: null);

        var result = await AdminDashboardEndpointsExtensions.GetSummaryAsync(
            Guid.NewGuid(), Sender(h), CancellationToken.None);

        var problem = Assert.IsType<ProblemHttpResult>(result);
        Assert.Equal(StatusCodes.Status404NotFound, problem.StatusCode);
        Assert.Equal("admin_dashboard.organization_not_found", problem.ProblemDetails.Extensions["code"]);
    }

    private static HandlerMediator Sender(AdminDashboardSummaryTestHarness h) => new(async (request, ct) => request switch
    {
        GetAdminDashboardSummaryQuery query => await h.Summary.Handle(query, ct),
        _ => throw new NotSupportedException(request.GetType().Name),
    });
}
