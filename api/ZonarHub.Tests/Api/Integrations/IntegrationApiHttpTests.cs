using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using ZonarHub.ApiService.Endpoints.Admin.System.Organizations;
using ZonarHub.ApiService.Endpoints.Integrations;
using ZonarHub.ApiService.Security;
using ZonarHub.Application;
using ZonarHub.Application.Abstractions;
using ZonarHub.Application.Features.ApiKeys;
using ZonarHub.Application.Features.TournamentDraws;
using ZonarHub.Domain.Users;
using ZonarHub.Infrastructure.Auth;
using ZonarHub.Infrastructure.Persistence.InMemory;
using ZonarHub.Tests.Application.Integrations;
using static ZonarHub.Tests.Application.TournamentDraws.TournamentDrawBodies;

namespace ZonarHub.Tests.Api.Integrations;

/// <summary>
/// The API key scheme and the integration API v1 through a real HTTP pipeline (T2, S2): the production authentication,
/// authorization policies, rate limits and endpoints over in-memory stores. Integration endpoints accept only
/// <c>X-Api-Key</c>, admin endpoints only the bearer token; failures never reveal why a key was refused.
/// </summary>
public sealed class IntegrationApiHttpTests : IAsyncLifetime
{
    private const string JwtSecret = "integration-tests-signing-secret-0123456789abcdef";

    private readonly IntegrationTestHarness _h = new();
    private WebApplication _app = null!;
    private HttpClient _client = null!;
    private Guid _organizationId;
    private User _admin = null!;

    public int IntegrationPermitLimit { get; set; } = 50;

    public async Task InitializeAsync()
    {
        (_organizationId, _admin) = await _h.AdminOfNewOrganizationAsync();
        await StartAsync();
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _app.DisposeAsync();
    }

    // ---- Authentication ----

    [Fact]
    public async Task Integration_MissingMalformedUnknownWrongOrRevokedKey_AreTheSame401()
    {
        var key = await _h.CreateKeyAsync(_organizationId, "Bot", ApiKeyScopes.TournamentsRead);
        var revoked = await _h.CreateKeyAsync(_organizationId, "Old bot", ApiKeyScopes.TournamentsRead);
        await _h.RevokeKey.Handle(new RevokeApiKeyCommand(_organizationId, revoked.Id), CancellationToken.None);
        var presented = new[]
        {
            null,
            "not-a-key",
            $"zhk_{new string('Z', 12)}_{key.Key[^43..]}",
            key.Key[..^1] + (key.Key[^1] == 'a' ? 'b' : 'a'),
            revoked.Key,
        };

        var bodies = new List<string>();
        foreach (var value in presented)
        {
            using var response = await SendAsync(HttpMethod.Get, "/api/integrations/v1/tournaments", apiKey: value);
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            Assert.Equal("ApiKey", Assert.Single(response.Headers.WwwAuthenticate).Scheme);
            // The trace id differs per request; everything else must be identical.
            var body = JsonNode.Parse(await response.Content.ReadAsStringAsync())!.AsObject();
            body.Remove("traceId");
            bodies.Add(body.ToJsonString());
        }

        Assert.Single(bodies.Distinct());
        var problem = JsonNode.Parse(bodies[0])!;
        Assert.Equal("integrations.unauthorized", (string?)problem["code"]);
        Assert.Equal(401, (int?)problem["status"]);
        Assert.DoesNotContain("revoked", bodies[0], StringComparison.OrdinalIgnoreCase);
        Assert.Empty(_h.ApiKeys.Touches);
    }

    [Fact]
    public async Task Integration_KeyWithoutTheScope_Is403()
    {
        var reader = await _h.CreateKeyAsync(_organizationId, "Reader", ApiKeyScopes.TournamentsRead);
        var writer = await _h.CreateKeyAsync(_organizationId, "Writer", ApiKeyScopes.ResultsWrite);
        var tournament = SeedTournamentWithDraw(_organizationId);

        using var write = await SendAsync(
            HttpMethod.Put, $"/api/integrations/v1/tournaments/{tournament}/matches/KO-R1-M1/result", reader.Key, ResultBody(), "k1");
        using var list = await SendAsync(HttpMethod.Get, "/api/integrations/v1/tournaments", writer.Key);
        using var matches = await SendAsync(HttpMethod.Get, $"/api/integrations/v1/tournaments/{tournament}/matches", writer.Key);

        foreach (var response in new[] { write, list, matches })
        {
            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
            Assert.Equal("integrations.insufficient_scope", await CodeAsync(response));
        }

        Assert.Empty(_h.Draw.Draws.Writes);
    }

    [Fact]
    public async Task Integration_ABearerToken_IsNotAccepted()
    {
        using var response = await SendAsync(HttpMethod.Get, "/api/integrations/v1/tournaments", bearer: AdminToken());

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("integrations.unauthorized", await CodeAsync(response));
    }

    [Fact]
    public async Task Admin_AnApiKey_IsNotAccepted_ButTheBearerTokenIs()
    {
        var key = await _h.CreateKeyAsync(_organizationId, "Bot", ApiKeyScopes.TournamentsRead, ApiKeyScopes.ResultsWrite);
        var route = $"/api/admin/organizations/{_organizationId}/api-keys";

        using var withKey = await SendAsync(HttpMethod.Get, route, key.Key);
        using var withToken = await SendAsync(HttpMethod.Get, route, bearer: AdminToken());

        Assert.Equal(HttpStatusCode.Unauthorized, withKey.StatusCode);
        Assert.Equal(HttpStatusCode.OK, withToken.StatusCode);
    }

    // ---- Admin key endpoints ----

    [Fact]
    public async Task AdminKeys_CreateListRevoke_OverHttp()
    {
        var route = $"/api/admin/organizations/{_organizationId}/api-keys";

        using var create = await SendAsync(
            HttpMethod.Post, route, bearer: AdminToken(), body: new { name = "WhatsApp bot", scopes = new[] { "results:write", "tournaments:read" } });
        var created = JsonNode.Parse(await create.Content.ReadAsStringAsync())!;
        using var list = await SendAsync(HttpMethod.Get, route, bearer: AdminToken());
        var listJson = await list.Content.ReadAsStringAsync();
        var id = (string)created["id"]!;
        using var revoke = await SendAsync(HttpMethod.Post, $"{route}/{id}/revoke", bearer: AdminToken());
        using var revokeAgain = await SendAsync(HttpMethod.Post, $"{route}/{id}/revoke", bearer: AdminToken());
        using var unknown = await SendAsync(HttpMethod.Post, $"{route}/{Guid.NewGuid()}/revoke", bearer: AdminToken());
        using var useRevoked = await SendAsync(HttpMethod.Get, "/api/integrations/v1/tournaments", (string)created["key"]!);

        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        Assert.Equal($"{route}/{id}", create.Headers.Location?.OriginalString);
        Assert.Equal(
            ["id", "name", "prefix", "scopes", "createdAtUtc", "lastUsedAtUtc", "revokedAtUtc", "key"],
            created.AsObject().Select(p => p.Key));
        Assert.Null(created["lastUsedAtUtc"]);
        Assert.Null(created["revokedAtUtc"]);
        Assert.Equal(HttpStatusCode.OK, list.StatusCode);
        var item = Assert.Single(JsonNode.Parse(listJson)!["items"]!.AsArray())!;
        Assert.Equal(
            ["id", "name", "prefix", "scopes", "createdAtUtc", "lastUsedAtUtc", "revokedAtUtc", "createdBy", "createdByUserId"],
            item.AsObject().Select(p => p.Key));
        Assert.Equal("Ana Admin", (string?)item["createdBy"]);
        Assert.DoesNotContain((string)created["key"]!, listJson, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.NoContent, revoke.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, revokeAgain.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        Assert.Equal("api_keys.not_found", await CodeAsync(unknown));
        Assert.Equal(HttpStatusCode.Unauthorized, useRevoked.StatusCode);
    }

    [Fact]
    public async Task AdminKeys_InvalidBodyAndDuplicateName_AreProblems()
    {
        var route = $"/api/admin/organizations/{_organizationId}/api-keys";
        await _h.CreateKeyAsync(_organizationId, "Bot", ApiKeyScopes.TournamentsRead);

        using var invalidScope = await SendAsync(HttpMethod.Post, route, bearer: AdminToken(), body: new { name = "X", scopes = new[] { "admin" } });
        using var duplicate = await SendAsync(HttpMethod.Post, route, bearer: AdminToken(), body: new { name = "bot", scopes = new[] { "tournaments:read" } });

        Assert.Equal(HttpStatusCode.BadRequest, invalidScope.StatusCode);
        Assert.Equal("api_keys.invalid_scope", await CodeAsync(invalidScope));
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Equal("api_keys.name_taken", await CodeAsync(duplicate));
    }

    [Fact]
    public async Task AdminKeys_AnotherTenantsOrganization_Is403()
    {
        var foreign = await _h.Draw.Tournaments.Users.SeedOrganizationAsync(Guid.NewGuid(), "Foreign");

        using var response = await SendAsync(HttpMethod.Get, $"/api/admin/organizations/{foreign.Id.Value}/api-keys", bearer: AdminToken());

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("tournaments.forbidden", await CodeAsync(response));
    }

    // ---- Integration endpoints ----

    [Fact]
    public async Task Integration_KeyOfOneOrganization_CannotReadOrWriteAnother()
    {
        var key = await _h.CreateKeyAsync(_organizationId, "Bot", ApiKeyScopes.TournamentsRead, ApiKeyScopes.ResultsWrite);
        var own = SeedTournamentWithDraw(_organizationId);
        var foreignOrganization = await _h.Draw.Tournaments.Users.SeedOrganizationAsync(Guid.NewGuid(), "Org B");
        var foreign = SeedTournamentWithDraw(foreignOrganization.Id.Value);

        using var list = await SendAsync(HttpMethod.Get, "/api/integrations/v1/tournaments?status=all", key.Key);
        using var matches = await SendAsync(HttpMethod.Get, $"/api/integrations/v1/tournaments/{foreign}/matches", key.Key);
        using var write = await SendAsync(
            HttpMethod.Put, $"/api/integrations/v1/tournaments/{foreign}/matches/KO-R1-M1/result", key.Key, ResultBody(), "k1");

        var items = JsonNode.Parse(await list.Content.ReadAsStringAsync())!["items"]!.AsArray();
        Assert.Equal([own.ToString()], items.Select(i => (string)i!["id"]!));
        Assert.Equal(HttpStatusCode.NotFound, matches.StatusCode);
        Assert.Equal("integrations.tournament_not_found", await CodeAsync(matches));
        Assert.Equal(HttpStatusCode.NotFound, write.StatusCode);
        Assert.Equal("integrations.tournament_not_found", await CodeAsync(write));
        Assert.Empty(_h.Draw.Draws.Writes);
    }

    [Fact]
    public async Task Integration_Matches_FilterByStatusAndParticipantFromTheQueryString()
    {
        var key = await _h.CreateKeyAsync(_organizationId, "Bot", ApiKeyScopes.TournamentsRead);
        var tournament = _h.Draw.Tournaments.Tournaments.Seed(_organizationId, "Open");
        _h.Draw.Draws.SeedDraft(tournament, Knockout(4) with
        {
            Participants =
            [
                new DrawParticipantBody("p1", "Pérez / Núñez", ["José Pérez", "Ana Núñez"]),
                new DrawParticipantBody("p2", "Gómez / Ruiz", ["Luis Gómez", "Eva Ruiz"]),
                new DrawParticipantBody("p3", "Díaz / Sosa", ["Mía Díaz", "Teo Sosa"]),
                new DrawParticipantBody("p4", "Vega / Paz", ["Leo Vega", "Ema Paz"]),
            ],
        });

        using var response = await SendAsync(
            HttpMethod.Get, $"/api/integrations/v1/tournaments/{tournament.Id}/matches?status=pending&participant=JOSE", key.Key);
        using var invalid = await SendAsync(
            HttpMethod.Get, $"/api/integrations/v1/tournaments/{tournament.Id}/matches?status=later", key.Key);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var item = Assert.Single(JsonNode.Parse(await response.Content.ReadAsStringAsync())!["items"]!.AsArray())!;
        Assert.Equal(
            ["matchId", "roundName", "roundOrder", "position", "participants", "status", "result"],
            item.AsObject().Select(p => p.Key));
        Assert.Contains(item["participants"]!.AsArray(), p => (string?)p!["name"] == "Pérez / Núñez");
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        Assert.Equal("integrations.invalid_status_filter", await CodeAsync(invalid));
    }

    [Fact]
    public async Task Integration_Result_IsIdempotentPerKey_AndUpdatesTheDraw()
    {
        var key = await _h.CreateKeyAsync(_organizationId, "Bot", ApiKeyScopes.TournamentsRead, ApiKeyScopes.ResultsWrite);
        var tournament = SeedTournamentWithDraw(_organizationId);
        var route = $"/api/integrations/v1/tournaments/{tournament}/matches/KO-R1-M1/result";

        using var missingKey = await SendAsync(HttpMethod.Put, route, key.Key, ResultBody());
        using var first = await SendAsync(HttpMethod.Put, route, key.Key, ResultBody(), "msg-1");
        var firstBody = await first.Content.ReadAsStringAsync();
        using var replay = await SendAsync(HttpMethod.Put, route, key.Key, ResultBody(), "msg-1");
        using var reused = await SendAsync(HttpMethod.Put, route, key.Key, ResultBody("away"), "msg-1");

        Assert.Equal(HttpStatusCode.BadRequest, missingKey.StatusCode);
        Assert.Equal("integrations.idempotency_key_required", await CodeAsync(missingKey));
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.False(first.Headers.Contains("Idempotent-Replayed"));
        var json = JsonNode.Parse(firstBody)!;
        Assert.Equal(["match", "nextMatch"], json.AsObject().Select(p => p.Key));
        Assert.Equal("played", (string?)json["match"]!["status"]);
        Assert.Equal("KO-R2-M1", (string?)json["nextMatch"]!["matchId"]);
        Assert.Equal(HttpStatusCode.OK, replay.StatusCode);
        Assert.Equal("true", Assert.Single(replay.Headers.GetValues("Idempotent-Replayed")));
        Assert.Equal(firstBody, await replay.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.Conflict, reused.StatusCode);
        Assert.Equal("integrations.idempotency_key_reused", await CodeAsync(reused));
        Assert.Equal(["result:KO-R1-M1"], _h.Draw.Draws.Writes);
        Assert.Equal(key.Id, Assert.Single(_h.Draw.Draws.UpsertedOrigins)!.ApiKeyId);
    }

    [Fact]
    public async Task Integration_EachCall_RecordsTheLastUseAtMostOncePerMinute()
    {
        var key = await _h.CreateKeyAsync(_organizationId, "Bot", ApiKeyScopes.TournamentsRead);

        using var first = await SendAsync(HttpMethod.Get, "/api/integrations/v1/tournaments", key.Key);
        using var second = await SendAsync(HttpMethod.Get, "/api/integrations/v1/tournaments", key.Key);

        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.Equal(IntegrationTestHarness.Now, _h.ApiKeys.Rows.Single(r => r.Id == key.Id).LastUsedAtUtc);
        Assert.Single(_h.ApiKeys.Touches);
    }

    [Fact]
    public async Task Integration_IsRateLimitedPerKey()
    {
        await RestartAsync(permitLimit: 2);
        var busy = await _h.CreateKeyAsync(_organizationId, "Busy bot", ApiKeyScopes.TournamentsRead);
        var other = await _h.CreateKeyAsync(_organizationId, "Other bot", ApiKeyScopes.TournamentsRead);

        using var one = await SendAsync(HttpMethod.Get, "/api/integrations/v1/tournaments", busy.Key);
        using var two = await SendAsync(HttpMethod.Get, "/api/integrations/v1/tournaments", busy.Key);
        using var three = await SendAsync(HttpMethod.Get, "/api/integrations/v1/tournaments", busy.Key);
        using var otherKey = await SendAsync(HttpMethod.Get, "/api/integrations/v1/tournaments", other.Key);

        Assert.Equal(HttpStatusCode.OK, two.StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, three.StatusCode);
        Assert.Equal("integrations.rate_limited", await CodeAsync(three));
        Assert.NotNull(three.Headers.RetryAfter);
        Assert.Equal(HttpStatusCode.OK, otherKey.StatusCode);
    }

    [Fact]
    public void Options_IntegrationPermitLimit_DefaultsToSixtyAndMustBePositive()
    {
        Assert.Equal(60, SecurityOptions([]).IntegrationPermitLimit);

        var error = Assert.Throws<OptionsValidationException>(() => SecurityOptions(new() { ["Security:IntegrationPermitLimit"] = "0" }));
        Assert.Contains("Security:IntegrationPermitLimit must be greater than zero.", error.Failures);
    }

    // ---- Helpers ----

    private Guid SeedTournamentWithDraw(Guid organizationId)
    {
        var tournament = _h.Draw.Tournaments.Tournaments.Seed(organizationId, "Open");
        _h.Draw.Draws.SeedDraft(tournament, Knockout(4));
        return tournament.Id;
    }

    private static object ResultBody(string winnerSide = "home") => new
    {
        status = "completed",
        sets = winnerSide == "home"
            ? new[] { new { home = 6, away = 4 }, new { home = 6, away = 3 } }
            : new[] { new { home = 4, away = 6 }, new { home = 3, away = 6 } },
        winnerSide,
        source = new { channel = "whatsapp", reference = "wamid.1", reportedBy = "Juan" },
    };

    private string AdminToken()
    {
        var service = new JwtTokenService(
            Options.Create(new JwtOptions { Secret = JwtSecret }), TimeProvider.System);
        return service.GenerateAccessToken(_admin);
    }

    private async Task<HttpResponseMessage> SendAsync(
        HttpMethod method,
        string path,
        string? apiKey = null,
        object? body = null,
        string? idempotencyKey = null,
        string? bearer = null)
    {
        using var request = new HttpRequestMessage(method, path);
        if (apiKey is not null)
            request.Headers.Add("X-Api-Key", apiKey);
        if (idempotencyKey is not null)
            request.Headers.Add("Idempotency-Key", idempotencyKey);
        if (bearer is not null)
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearer);
        if (body is not null)
            request.Content = JsonContent.Create(body);

        return await _client.SendAsync(request);
    }

    private static async Task<string?> CodeAsync(HttpResponseMessage response) =>
        (string?)JsonNode.Parse(await response.Content.ReadAsStringAsync())!["code"];

    private async Task RestartAsync(int permitLimit)
    {
        await DisposeAsync();
        IntegrationPermitLimit = permitLimit;
        await StartAsync();
    }

    private async Task StartAsync()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            EnvironmentName = "Production",
            ContentRootPath = AppContext.BaseDirectory,
        });
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Authentication:Jwt:Secret"] = JwtSecret,
            ["Security:IntegrationPermitLimit"] = IntegrationPermitLimit.ToString(System.Globalization.CultureInfo.InvariantCulture),
        });

        var users = _h.Draw.Tournaments.Users;
        builder.Services.AddProblemDetails();
        builder.Services.AddApplication();
        builder.Services.AddApiAuthentication(builder.Configuration);
        builder.Services.AddApiSecurity(builder.Configuration);
        builder.Services.AddSingleton<IClock>(_h.Clock);
        builder.Services.AddSingleton<ICurrentUser>(users.CurrentUser);
        builder.Services.AddSingleton<IUserRepository>(users.Users);
        builder.Services.AddSingleton<IOrganizationRepository>(users.Organizations);
        builder.Services.AddSingleton<IApiKeyRepository>(_h.ApiKeys);
        builder.Services.AddSingleton<IIntegrationIdempotencyStore>(_h.Idempotency);
        builder.Services.AddSingleton<ITournamentAdminRepository>(_h.Draw.Tournaments.Tournaments);
        builder.Services.AddSingleton<ITournamentDrawRepository>(_h.Draw.Draws);
        builder.Services.AddSingleton<ICourtRepository>(_h.Draw.Courts);
        builder.Services.AddSingleton<IComplexRepository>(_h.Draw.Complexes);
        builder.Services.AddSingleton<ISportRepository>(new InMemorySportRepository(_h.SportStore));
        builder.Services.AddSingleton<ITournamentModalityRepository>(_h.Modalities);

        _app = builder.Build();
        _app.UseApiSecurity();
        _app.UseAuthentication();
        _app.UseAuthorization();
        _app.MapOrganizationApiKeysEndpoints();
        _app.MapIntegrationsV1Endpoints();
        await _app.StartAsync();
        _client = new HttpClient { BaseAddress = new Uri(_app.Urls.First()) };
    }

    private static ApiSecurityOptions SecurityOptions(Dictionary<string, string?> settings)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddApiSecurity(configuration);
        return services.BuildServiceProvider().GetRequiredService<IOptions<ApiSecurityOptions>>().Value;
    }
}
