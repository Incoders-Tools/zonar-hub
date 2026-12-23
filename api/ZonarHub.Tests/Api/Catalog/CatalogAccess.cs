using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using ZonarHub.Application.Features.AdminTournaments;
using ZonarHub.Application.Features.Complexes.Create;
using ZonarHub.Application.Features.Complexes.Delete;
using ZonarHub.Application.Features.Complexes.GetAll;
using ZonarHub.Application.Features.Complexes.Update;
using ZonarHub.Application.Features.Courts.Create;
using ZonarHub.Application.Features.Courts.Delete;
using ZonarHub.Application.Features.Courts.GetAll;
using ZonarHub.Application.Features.Courts.GetByComplexId;
using ZonarHub.Application.Features.Courts.GetById;
using ZonarHub.Application.Features.Courts.Update;
using ZonarHub.Domain.Organizations;
using ZonarHub.Domain.Users;
using ZonarHub.Tests.Application.Complexes;

namespace ZonarHub.Tests.Api.Catalog;

/// <summary>Who calls an organization-scoped catalog endpoint, relative to the organization it targets.</summary>
public enum CatalogCaller
{
    /// <summary>An administrator of another tenant.</summary>
    ForeignAdmin,

    /// <summary>An administrator of the organization's tenant.</summary>
    SameTenantAdmin,

    /// <summary>A system administrator without a tenant.</summary>
    SystemAdmin,
}

internal static class CatalogAccess
{
    /// <summary>Seeds an organization of a fresh tenant and signs in <paramref name="caller"/> relative to it.</summary>
    public static async Task<(ComplexesTestHarness Harness, Organization Organization)> ArrangeAsync(CatalogCaller caller)
    {
        var h = new ComplexesTestHarness();
        var tenant = Guid.NewGuid();
        var organization = await h.SeedOrganizationAsync(tenant);
        await h.AuthenticateAsync(
            caller == CatalogCaller.SystemAdmin ? UserRole.SystemAdmin : UserRole.Admin,
            caller switch
            {
                CatalogCaller.ForeignAdmin => Guid.NewGuid(),
                CatalogCaller.SameTenantAdmin => tenant,
                _ => null,
            });
        return (h, organization);
    }

    /// <summary>The real complex and court handlers of <paramref name="h"/> behind a mediator.</summary>
    public static HandlerMediator Mediator(ComplexesTestHarness h) => new(async (request, ct) => request switch
    {
        GetComplexesQuery query => await h.List.Handle(query, ct),
        CreateComplexCommand command => await h.Create.Handle(command, ct),
        UpdateComplexCommand command => await h.Update.Handle(command, ct),
        DeleteComplexCommand command => await h.Delete.Handle(command, ct),
        GetAllCourtsQuery query => await h.ListAllCourts.Handle(query, ct),
        GetCourtByIdQuery query => await h.GetCourt.Handle(query, ct),
        GetCourtsByComplexIdQuery query => await h.ListCourts.Handle(query, ct),
        CreateCourtCommand command => await h.CreateCourt.Handle(command, ct),
        UpdateCourtCommand command => await h.UpdateCourt.Handle(command, ct),
        DeleteCourtCommand command => await h.DeleteCourt.Handle(command, ct),
        _ => throw new NotSupportedException(request.GetType().Name),
    });

    /// <summary>The cross-organization refusal shared with the tournament endpoints: 403 with a stable code.</summary>
    public static void AssertForbidden(IResult result)
    {
        var problem = Assert.IsType<ProblemHttpResult>(result);
        Assert.Equal(StatusCodes.Status403Forbidden, problem.StatusCode);
        Assert.Equal(AdminTournamentErrors.Forbidden.Code, problem.ProblemDetails.Extensions["code"]);
        Assert.Equal(AdminTournamentErrors.Forbidden.MessageKey, problem.ProblemDetails.Detail);
    }

    public static void AssertNotFound(IResult result, string code)
    {
        var problem = Assert.IsType<ProblemHttpResult>(result);
        Assert.Equal(StatusCodes.Status404NotFound, problem.StatusCode);
        Assert.Equal(code, problem.ProblemDetails.Extensions["code"]);
    }

    public static int StatusOf(IResult result) =>
        Assert.IsAssignableFrom<IStatusCodeHttpResult>(result).StatusCode!.Value;

    public static T ValueOf<T>(IResult result) =>
        Assert.IsAssignableFrom<T>(Assert.IsAssignableFrom<IValueHttpResult>(result).Value);
}
