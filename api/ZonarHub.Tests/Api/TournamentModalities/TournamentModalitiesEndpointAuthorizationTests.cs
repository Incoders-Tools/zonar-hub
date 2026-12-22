using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using ZonarHub.ApiService.Endpoints.Admin.Catalog.TournamentModalities;

namespace ZonarHub.Tests.Api.TournamentModalities;

/// <summary>
/// The modalities catalog is global (S11): organization administrators read it for the tournament form, but only system
/// administrators create, update or delete modalities.
/// </summary>
public class TournamentModalitiesEndpointAuthorizationTests
{
    private const string Prefix = "/api/admin/tournament-modalities";

    [Theory]
    [InlineData("GET", Prefix + "/")]
    [InlineData("GET", Prefix + "/{id:guid}")]
    public void Reads_StayOpenToAdministrators(string method, string route)
    {
        var endpoint = Endpoint(method, route);

        var policies = Policies(endpoint);
        Assert.Equal(["AdminOrAbove"], policies);
        Assert.Null(endpoint.Metadata.GetMetadata<IAllowAnonymous>());
    }

    [Theory]
    [InlineData("POST", Prefix + "/")]
    [InlineData("PUT", Prefix + "/{id:guid}")]
    [InlineData("DELETE", Prefix + "/{id:guid}")]
    public void Writes_RequireTheSystemAdminPolicy_AndDocumentForbidden(string method, string route)
    {
        var endpoint = Endpoint(method, route);

        Assert.Equal(["AdminOrAbove", "SystemAdminOnly"], Policies(endpoint));
        Assert.Null(endpoint.Metadata.GetMetadata<IAllowAnonymous>());
        Assert.Contains(
            endpoint.Metadata.GetOrderedMetadata<IProducesResponseTypeMetadata>(),
            p => p.StatusCode == StatusCodes.Status403Forbidden);
        Assert.Contains(
            "system administrators",
            endpoint.Metadata.GetMetadata<IEndpointDescriptionMetadata>()?.Description ?? string.Empty,
            StringComparison.Ordinal);
    }

    private static string[] Policies(RouteEndpoint endpoint) =>
        endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>()
            .Select(a => a.Policy!)
            .Order(StringComparer.Ordinal)
            .ToArray();

    private static RouteEndpoint Endpoint(string method, string route)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Services.AddSingleton<ISender, UnusedSender>();
        var app = builder.Build();
        app.MapTournamentModalitiesEndpoints();

        return ((IEndpointRouteBuilder)app).DataSources
            .SelectMany(source => source.Endpoints)
            .OfType<RouteEndpoint>()
            .Single(e => e.RoutePattern.RawText == route
                && e.Metadata.GetMetadata<HttpMethodMetadata>()!.HttpMethods.Single() == method);
    }

    private sealed class UnusedSender : ISender
    {
        public Task<TResponse> Send<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task Send<TRequest>(TRequest request, CancellationToken cancellationToken = default)
            where TRequest : IRequest =>
            throw new NotSupportedException();

        public Task<object?> Send(object request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public IAsyncEnumerable<TResponse> CreateStream<TResponse>(IStreamRequest<TResponse> request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public IAsyncEnumerable<object?> CreateStream(object request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }
}
