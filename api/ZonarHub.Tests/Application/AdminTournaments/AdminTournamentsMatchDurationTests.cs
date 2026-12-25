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
/// The tournament's fixed match duration (S3 of match-scheduling): 15 to 300 minutes, 90 by default; an update without it
/// keeps the stored value.
/// </summary>
public class AdminTournamentsMatchDurationTests
{
    private static readonly DateTime Now = new(2026, 5, 1, 8, 0, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData(null, 90)]
    [InlineData(15, 15)]
    [InlineData(60, 60)]
    [InlineData(300, 300)]
    public async Task Create_StoresTheDuration_NinetyByDefault(int? requested, int stored)
    {
        var (h, orgId) = await OwnTenantAsync();

        var result = await h.Create.Handle(
            AdminTournamentsItemAccessTests.CreateCommand(orgId) with { MatchDurationMinutes = requested }, CancellationToken.None);

        Assert.Equal(stored, result.Value.MatchDurationMinutes);
        Assert.Equal(stored, Assert.Single(h.Tournaments.Added).MatchDurationMinutes);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(14)]
    [InlineData(301)]
    public async Task Create_DurationOutsideTheRange_IsRefusedWithoutWriting(int minutes)
    {
        var (h, orgId) = await OwnTenantAsync();

        var result = await h.Create.Handle(
            AdminTournamentsItemAccessTests.CreateCommand(orgId) with { MatchDurationMinutes = minutes }, CancellationToken.None);

        Assert.Equal(AdminTournamentErrors.InvalidMatchDuration, result.Error);
        Assert.Equal("tournaments.invalid_match_duration", result.Error.Code);
        Assert.Empty(h.Tournaments.Added);
    }

    [Theory]
    [InlineData(null, 75)]
    [InlineData(15, 15)]
    [InlineData(120, 120)]
    public async Task Update_SetsTheDuration_AndWithoutItKeepsTheStoredOne(int? requested, int stored)
    {
        var (h, orgId) = await OwnTenantAsync();
        var tournament = await h.Tournaments.UpdateAsync(h.Tournaments.Seed(orgId, "Open A") with { MatchDurationMinutes = 75 });
        h.Tournaments.Updated.Clear();

        var result = await h.Update.Handle(
            AdminTournamentsItemAccessTests.UpdateCommand(tournament.Id) with { MatchDurationMinutes = requested }, CancellationToken.None);

        Assert.Equal(stored, result.Value.MatchDurationMinutes);
        Assert.Equal(stored, Assert.Single(h.Tournaments.Updated).MatchDurationMinutes);
    }

    [Theory]
    [InlineData(14)]
    [InlineData(301)]
    public async Task Update_DurationOutsideTheRange_IsRefusedWithoutWriting(int minutes)
    {
        var (h, orgId) = await OwnTenantAsync();
        var tournament = h.Tournaments.Seed(orgId, "Open A");

        var result = await h.Update.Handle(
            AdminTournamentsItemAccessTests.UpdateCommand(tournament.Id) with { MatchDurationMinutes = minutes }, CancellationToken.None);

        Assert.Equal(AdminTournamentErrors.InvalidMatchDuration, result.Error);
        Assert.Empty(h.Tournaments.Updated);
    }

    [Fact]
    public async Task Endpoints_ForwardTheDuration_AndAnInvalidOneIsBadRequest()
    {
        var (h, orgId) = await OwnTenantAsync();
        var sender = new DirectSender(h);
        var create = new CreateTournamentRequest(
            orgId, "Open Cup", null, null, Guid.NewGuid(), null, null, null, null, null, null,
            new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 2), null, null, null, null, null, null, null,
            null, null, null, null, null, true, null, MatchDurationMinutes: 60);

        var created = Assert.IsType<Created<TournamentResponse>>(
            await AdminTournamentsEndpointsExtensions.CreateAsync(create, sender, CancellationToken.None)).Value!;
        var update = new UpdateTournamentRequest(
            "Open Cup", null, null, Guid.NewGuid(), null, null, null, null, null, null,
            new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 2), null, null, null, null, null, null, null,
            null, null, null, null, null, true, null, MatchDurationMinutes: 45);
        var updated = Assert.IsType<Ok<TournamentResponse>>(
            await AdminTournamentsEndpointsExtensions.UpdateAsync(created.Id, update, sender, CancellationToken.None)).Value!;
        var refused = await AdminTournamentsEndpointsExtensions.UpdateAsync(
            created.Id, update with { MatchDurationMinutes = 10 }, sender, CancellationToken.None);

        Assert.Equal((60, 45), (created.MatchDurationMinutes, updated.MatchDurationMinutes));
        AssertProblem(refused, StatusCodes.Status400BadRequest, "tournaments.invalid_match_duration");
    }

    [Fact]
    public async Task Endpoints_WithoutTheDuration_KeepTheirPreviousBehavior()
    {
        var (h, orgId) = await OwnTenantAsync();
        var create = new CreateTournamentRequest(
            orgId, "Open Cup", null, null, Guid.NewGuid(), null, null, null, null, null, null,
            new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 2), null, null, null, null, null, null, null,
            null, null, null, null, null, true, null, CategoryTolerance: 2);

        var created = Assert.IsType<Created<TournamentResponse>>(
            await AdminTournamentsEndpointsExtensions.CreateAsync(create, new DirectSender(h), CancellationToken.None)).Value!;

        Assert.Equal((2, 90), (created.CategoryTolerance, created.MatchDurationMinutes));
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
