using System.Net;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;

namespace ZonarHub.Tests.Api.Health;

/// <summary>
/// Hosted environments probe <c>/alive</c> (the Railway deploy healthcheck), so it answers in every environment without
/// a token and reveals only the aggregate status. <c>/health</c>, which runs every check, stays Development only.
/// </summary>
public class HealthEndpointsTests
{
    private const string FailureDetail = "connection to db-secret-host refused";

    [Fact]
    public async Task Alive_OutsideDevelopment_AnswersHealthyWithTheStatusOnly()
    {
        await using var app = await StartAsync(Environments.Production);

        using var response = await Get(app, "/alive");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/plain", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Alive_WhenALiveCheckFails_AnswersUnhealthyWithoutCheckNamesOrExceptionText()
    {
        await using var app = await StartAsync(
            Environments.Production,
            checks => checks.AddCheck(
                "database-link",
                () => throw new InvalidOperationException(FailureDetail),
                ["live"]));

        using var response = await Get(app, "/alive");
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("Unhealthy", body);
        Assert.DoesNotContain("database-link", body);
        Assert.DoesNotContain(FailureDetail, body);
    }

    [Fact]
    public async Task Alive_IgnoresChecksNotTaggedLive()
    {
        await using var app = await StartAsync(
            Environments.Production,
            checks => checks.AddCheck("readiness-only", () => HealthCheckResult.Unhealthy()));

        using var response = await Get(app, "/alive");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Alive_IsAnonymous_EvenWhenEveryOtherEndpointRequiresAnAuthenticatedUser()
    {
        await using var app = await StartAsync(Environments.Production, requireAuthenticatedUser: true);

        using var alive = await Get(app, "/alive");
        using var other = await Get(app, "/private");

        Assert.Equal(HttpStatusCode.OK, alive.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, other.StatusCode);
    }

    [Fact]
    public async Task Health_OutsideDevelopment_IsNotMapped()
    {
        await using var app = await StartAsync(Environments.Production);

        using var response = await Get(app, "/health");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Development_KeepsBothEndpoints()
    {
        await using var app = await StartAsync(Environments.Development);

        using var health = await Get(app, "/health");
        using var alive = await Get(app, "/alive");

        Assert.Equal(HttpStatusCode.OK, health.StatusCode);
        Assert.Equal("Healthy", await health.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.OK, alive.StatusCode);
    }

    private static async Task<WebApplication> StartAsync(
        string environment,
        Action<IHealthChecksBuilder>? configureChecks = null,
        bool requireAuthenticatedUser = false)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            EnvironmentName = environment,
            ContentRootPath = AppContext.BaseDirectory,
        });
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.AddDefaultHealthChecks();
        configureChecks?.Invoke(builder.Services.AddHealthChecks());

        if (requireAuthenticatedUser)
        {
            builder.Services.AddAuthentication("Test").AddCookie("Test", options =>
                options.Events.OnRedirectToLogin = context =>
                {
                    context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                    return Task.CompletedTask;
                });
            builder.Services.AddAuthorization(options =>
                options.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
        }

        var app = builder.Build();
        if (requireAuthenticatedUser)
        {
            app.UseAuthentication();
            app.UseAuthorization();
            app.MapGet("/private", () => "private");
        }

        app.MapDefaultEndpoints();
        await app.StartAsync();
        return app;
    }

    private static async Task<HttpResponseMessage> Get(WebApplication app, string path)
    {
        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.First()) };
        return await client.GetAsync(path);
    }
}
