using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using ZonarHub.ApiService.Endpoints.Admin.Circuit.Tournaments;
using ZonarHub.Application.Features.AdminTournaments;
using ZonarHub.Application.Features.AdminTournaments.Create;
using ZonarHub.Application.Features.AdminTournaments.Update;
using ZonarHub.Domain.Users;
using static ZonarHub.Tests.Api.Registrations.AdminPlayersEndpointTests;

namespace ZonarHub.Tests.Application.AdminTournaments;

/// <summary>
/// The tournament's category tolerance (S4 of registration-experience): levels a player's category may differ from the
/// required one, 0 to 3, 0 by default; an update without it keeps the stored value.
/// </summary>
public class AdminTournamentsCategoryToleranceTests
{
    private static readonly DateTime Now = new(2026, 5, 1, 8, 0, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData(null, 0)]
    [InlineData(0, 0)]
    [InlineData(2, 2)]
    [InlineData(3, 3)]
    public async Task Create_StoresTheTolerance_ZeroByDefault(int? requested, int stored)
    {
        var (h, orgId) = await OwnTenantAsync();

        var result = await h.Create.Handle(
            AdminTournamentsItemAccessTests.CreateCommand(orgId) with { CategoryTolerance = requested }, CancellationToken.None);

        Assert.Equal(stored, result.Value.CategoryTolerance);
        Assert.Equal(stored, Assert.Single(h.Tournaments.Added).CategoryTolerance);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(4)]
    public async Task Create_ToleranceOutsideZeroToThree_IsRefusedWithoutWriting(int tolerance)
    {
        var (h, orgId) = await OwnTenantAsync();

        var result = await h.Create.Handle(
            AdminTournamentsItemAccessTests.CreateCommand(orgId) with { CategoryTolerance = tolerance }, CancellationToken.None);

        Assert.Equal(AdminTournamentErrors.InvalidCategoryTolerance, result.Error);
        Assert.Equal("tournaments.invalid_category_tolerance", result.Error.Code);
        Assert.Empty(h.Tournaments.Added);
    }

    [Theory]
    [InlineData(null, 2)]
    [InlineData(0, 0)]
    [InlineData(3, 3)]
    public async Task Update_SetsTheTolerance_AndWithoutItKeepsTheStoredOne(int? requested, int stored)
    {
        var (h, orgId) = await OwnTenantAsync();
        var tournament = await h.Tournaments.UpdateAsync(h.Tournaments.Seed(orgId, "Open A") with { CategoryTolerance = 2 });
        h.Tournaments.Updated.Clear();

        var result = await h.Update.Handle(
            AdminTournamentsItemAccessTests.UpdateCommand(tournament.Id) with { CategoryTolerance = requested }, CancellationToken.None);

        Assert.Equal(stored, result.Value.CategoryTolerance);
        Assert.Equal(stored, Assert.Single(h.Tournaments.Updated).CategoryTolerance);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(4)]
    public async Task Update_ToleranceOutsideZeroToThree_IsRefusedWithoutWriting(int tolerance)
    {
        var (h, orgId) = await OwnTenantAsync();
        var tournament = h.Tournaments.Seed(orgId, "Open A");

        var result = await h.Update.Handle(
            AdminTournamentsItemAccessTests.UpdateCommand(tournament.Id) with { CategoryTolerance = tolerance }, CancellationToken.None);

        Assert.Equal(AdminTournamentErrors.InvalidCategoryTolerance, result.Error);
        Assert.Empty(h.Tournaments.Updated);
    }

    [Fact]
    public async Task Endpoints_ForwardTheTolerance_AndAnInvalidOneIsBadRequest()
    {
        var (h, orgId) = await OwnTenantAsync();
        var sender = new DirectSender(h);
        var create = new CreateTournamentRequest(
            orgId, "Open Cup", null, null, Guid.NewGuid(), null, null, null, null, null, null,
            new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 2), null, null, null, null, null, null, null,
            null, null, null, null, null, true, null, CategoryTolerance: 1);

        var created = Assert.IsType<Created<TournamentResponse>>(
            await AdminTournamentsEndpointsExtensions.CreateAsync(create, sender, CancellationToken.None)).Value!;
        var update = new UpdateTournamentRequest(
            "Open Cup", null, null, Guid.NewGuid(), null, null, null, null, null, null,
            new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 2), null, null, null, null, null, null, null,
            null, null, null, null, null, true, null, CategoryTolerance: 3);
        var updated = Assert.IsType<Ok<TournamentResponse>>(
            await AdminTournamentsEndpointsExtensions.UpdateAsync(created.Id, update, sender, CancellationToken.None)).Value!;
        var refused = await AdminTournamentsEndpointsExtensions.UpdateAsync(
            created.Id, update with { CategoryTolerance = 9 }, sender, CancellationToken.None);

        Assert.Equal((1, 3), (created.CategoryTolerance, updated.CategoryTolerance));
        AssertProblem(refused, StatusCodes.Status400BadRequest, "tournaments.invalid_category_tolerance");
    }

    [Fact]
    public void CreateRequest_OmittingTheTolerance_LeavesItUnset()
    {
        var create = System.Text.Json.JsonSerializer.Deserialize<CreateTournamentRequest>(
            """{"organizationId":"6f1c2a4e-0000-0000-0000-000000000001","name":"Open","sportId":"6f1c2a4e-0000-0000-0000-000000000002","startDate":"2026-06-01","endDate":"2026-06-02","isActive":true}""",
            new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web))!;

        Assert.Null(create.CategoryTolerance);
    }

    private static async Task<(AdminTournamentsListTestHarness Harness, Guid OrganizationId)> OwnTenantAsync()
    {
        var h = new AdminTournamentsListTestHarness(Now);
        var tenant = Guid.NewGuid();
        var org = await h.Users.SeedOrganizationAsync(tenant, "Org A");
        await AdminTournamentsItemAccessTests.AuthenticateAsync(h, UserRole.Admin, tenant);
        return (h, org.Id.Value);
    }

    private sealed class DirectSender(AdminTournamentsListTestHarness h) : MediatR.ISender
    {
        public async Task<TResponse> Send<TResponse>(MediatR.IRequest<TResponse> request, CancellationToken cancellationToken = default)
        {
            object result = request switch
            {
                CreateTournamentCommand command => await h.Create.Handle(command, cancellationToken),
                UpdateTournamentCommand command => await h.Update.Handle(command, cancellationToken),
                _ => throw new NotSupportedException(request.GetType().Name),
            };
            return (TResponse)result;
        }

        public Task Send<TRequest>(TRequest request, CancellationToken cancellationToken = default)
            where TRequest : MediatR.IRequest => throw new NotSupportedException();

        public Task<object?> Send(object request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public IAsyncEnumerable<TResponse> CreateStream<TResponse>(MediatR.IStreamRequest<TResponse> request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public IAsyncEnumerable<object?> CreateStream(object request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }
}
