using MediatR;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using ZonarHub.ApiService.Endpoints.Auth;
using ZonarHub.Application.Features.Auth;
using ZonarHub.Application.Features.Auth.RefreshToken;
using ZonarHub.Domain.Users;
using ZonarHub.Tests.Application.Auth;

namespace ZonarHub.Tests.Api.Auth;

public sealed class RefreshTokenEndpointTests
{
    private static readonly DateTime Now = new(2026, 5, 1, 9, 30, 0, DateTimeKind.Utc);

    [Fact]
    public async Task ValidToken_ReturnsOkWithRotatedSession()
    {
        var h = new RefreshTokenHandlerTests.RefreshTestHarness(Now);
        var tenant = await h.CreateTenantAsync();
        await h.CreateUserAsync(tenant.Id.Value, refreshToken: "old-refresh", expiresAtUtc: Now.AddDays(3));

        var result = await RefreshAsync(h, "old-refresh");

        var ok = Assert.IsType<Ok<AuthResponse>>(result);
        Assert.Equal("refresh-1", ok.Value!.RefreshToken);
    }

    [Fact]
    public async Task RotatedToken_ReturnsUnauthorizedProblemWithCode()
    {
        var h = new RefreshTokenHandlerTests.RefreshTestHarness(Now);
        var tenant = await h.CreateTenantAsync();
        await h.CreateUserAsync(tenant.Id.Value, refreshToken: "old-refresh", expiresAtUtc: Now.AddDays(3));
        Assert.IsType<Ok<AuthResponse>>(await RefreshAsync(h, "old-refresh"));

        var result = await RefreshAsync(h, "old-refresh");

        AssertUnauthorized(result, UserErrors.InvalidRefreshToken);
    }

    [Fact]
    public async Task ExpiredToken_ReturnsUnauthorizedProblemWithCode()
    {
        var h = new RefreshTokenHandlerTests.RefreshTestHarness(Now);
        var tenant = await h.CreateTenantAsync();
        await h.CreateUserAsync(tenant.Id.Value, refreshToken: "expired-refresh", expiresAtUtc: Now.AddMinutes(-1));

        var result = await RefreshAsync(h, "expired-refresh");

        AssertUnauthorized(result, UserErrors.InvalidRefreshToken);
    }

    [Fact]
    public async Task UnknownToken_ReturnsUnauthorizedProblemWithCode()
    {
        var h = new RefreshTokenHandlerTests.RefreshTestHarness(Now);

        var result = await RefreshAsync(h, "unknown-refresh");

        AssertUnauthorized(result, UserErrors.InvalidRefreshToken);
    }

    [Fact]
    public async Task InactiveUser_ReturnsUnauthorizedProblemWithCode()
    {
        var h = new RefreshTokenHandlerTests.RefreshTestHarness(Now);
        var tenant = await h.CreateTenantAsync();
        var user = await h.CreateUserAsync(tenant.Id.Value, refreshToken: "inactive-refresh", expiresAtUtc: Now.AddDays(3));
        Assert.True(user.UpdateAdminProfile(user.FullName, null, user.Role, isActive: false, null, Now).IsSuccess);

        var result = await RefreshAsync(h, "inactive-refresh");

        AssertUnauthorized(result, UserErrors.Inactive);
    }

    private static void AssertUnauthorized(IResult result, ZonarHub.Domain.Common.Error expected)
    {
        var problem = Assert.IsType<ProblemHttpResult>(result);
        Assert.Equal(StatusCodes.Status401Unauthorized, problem.StatusCode);
        Assert.Equal(expected.Code, problem.ProblemDetails.Extensions["code"]);
        Assert.Equal(expected.MessageKey, problem.ProblemDetails.Detail);
    }

    private static Task<IResult> RefreshAsync(RefreshTokenHandlerTests.RefreshTestHarness h, string token) =>
        AuthEndpointsExtensions.RefreshAsync(
            new RefreshRequest(token),
            new RefreshHandlerSender(h.Refresh),
            CancellationToken.None);

    /// <summary>
    /// Routes the refresh command to the real handler so the endpoint maps genuine handler results.
    /// </summary>
    private sealed class RefreshHandlerSender(RefreshTokenHandler handler) : ISender
    {
        public async Task<TResponse> Send<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken = default)
        {
            var command = Assert.IsType<RefreshTokenCommand>(request);
            object result = await handler.Handle(command, cancellationToken);
            return (TResponse)result;
        }

        public Task Send<TRequest>(TRequest request, CancellationToken cancellationToken = default)
            where TRequest : IRequest =>
            throw new NotSupportedException();

        public Task<object?> Send(object request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public IAsyncEnumerable<TResponse> CreateStream<TResponse>(
            IStreamRequest<TResponse> request,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public IAsyncEnumerable<object?> CreateStream(object request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }
}
