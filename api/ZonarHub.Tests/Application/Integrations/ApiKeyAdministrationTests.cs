using System.Text.Json;
using ZonarHub.Application.Features.AdminTournaments;
using ZonarHub.Application.Features.ApiKeys;
using ZonarHub.Domain.Users;

namespace ZonarHub.Tests.Application.Integrations;

/// <summary>
/// Organization API keys (T2, S2): the full key is returned only on creation and stored only as its hash, the list
/// never carries it, names are required and unique among the organization's active keys, scopes come from a closed set,
/// revocation is idempotent and every use case applies the organization access rule.
/// </summary>
public class ApiKeyAdministrationTests
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    [Fact]
    public async Task Create_ReturnsTheFullKeyOnce_AndStoresOnlyItsHash()
    {
        var h = new IntegrationTestHarness();
        var (organizationId, admin) = await h.AdminOfNewOrganizationAsync();

        var created = await h.CreateKeyAsync(organizationId, "  WhatsApp bot ", ApiKeyScopes.ResultsWrite, ApiKeyScopes.TournamentsRead);

        Assert.Matches("^zhk_[0-9A-Za-z]{12}_[0-9A-Za-z]{43}$", created.Key);
        Assert.StartsWith($"zhk_{created.Prefix}_", created.Key, StringComparison.Ordinal);
        Assert.Equal("WhatsApp bot", created.Name);
        Assert.Equal([ApiKeyScopes.ResultsWrite, ApiKeyScopes.TournamentsRead], created.Scopes);
        Assert.Equal((IntegrationTestHarness.Now, (DateTime?)null, (DateTime?)null), (created.CreatedAtUtc, created.LastUsedAtUtc, created.RevokedAtUtc));
        var stored = Assert.Single(h.ApiKeys.Rows);
        Assert.Equal((created.Id, organizationId, created.Prefix, admin.Id.Value), (stored.Id, stored.OrganizationId, stored.Prefix, stored.CreatedByUserId));
        Assert.Equal(ApiKeyToken.Hash(created.Key), stored.SecretHash);
        Assert.Matches("^[0-9a-f]{64}$", stored.SecretHash);
        var secret = created.Key[(created.Key.LastIndexOf('_') + 1)..];
        Assert.DoesNotContain(secret, JsonSerializer.Serialize(stored, Web), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Create_TwoKeys_HaveDifferentPrefixesAndSecrets()
    {
        var h = new IntegrationTestHarness();
        var (organizationId, _) = await h.AdminOfNewOrganizationAsync();

        var first = await h.CreateKeyAsync(organizationId, "Bot 1", ApiKeyScopes.TournamentsRead);
        var second = await h.CreateKeyAsync(organizationId, "Bot 2", ApiKeyScopes.TournamentsRead);

        Assert.NotEqual(first.Prefix, second.Prefix);
        Assert.NotEqual(first.Key[^43..], second.Key[^43..]);
    }

    [Fact]
    public async Task List_NeverCarriesTheKeyOrItsHash_AndShowsTheCreatorNewestFirst()
    {
        var h = new IntegrationTestHarness();
        var (organizationId, admin) = await h.AdminOfNewOrganizationAsync();
        var older = await h.CreateKeyAsync(organizationId, "Old bot", ApiKeyScopes.TournamentsRead);
        h.Clock.UtcNow = IntegrationTestHarness.Now.AddMinutes(5);
        var newer = await h.CreateKeyAsync(organizationId, "New bot", ApiKeyScopes.ResultsWrite);

        var listed = await h.ListKeys.Handle(new ListApiKeysQuery(organizationId), CancellationToken.None);

        Assert.True(listed.IsSuccess);
        Assert.Equal([newer.Id, older.Id], listed.Value.Items.Select(item => item.Id));
        var item = listed.Value.Items[1];
        Assert.Equal(("Old bot", older.Prefix, "Ana Admin", (Guid?)admin.Id.Value), (item.Name, item.Prefix, item.CreatedBy, item.CreatedByUserId));
        var json = JsonSerializer.Serialize(listed.Value, Web);
        Assert.DoesNotContain(older.Key, json, StringComparison.Ordinal);
        Assert.DoesNotContain(newer.Key, json, StringComparison.Ordinal);
        Assert.DoesNotContain(h.ApiKeys.Rows[0].SecretHash, json, StringComparison.Ordinal);
        Assert.DoesNotContain("\"key\"", json, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(null, "api_keys.name_required")]
    [InlineData("   ", "api_keys.name_required")]
    [InlineData("x", null)]
    public async Task Create_Name_IsRequiredAndAtMostOneHundredCharacters(string? name, string? code)
    {
        var h = new IntegrationTestHarness();
        var (organizationId, _) = await h.AdminOfNewOrganizationAsync();

        var tooLong = await h.CreateKey.Handle(
            new CreateApiKeyCommand(organizationId, new CreateApiKeyBody(new string('a', 101), [ApiKeyScopes.TournamentsRead])), CancellationToken.None);
        var result = await h.CreateKey.Handle(
            new CreateApiKeyCommand(organizationId, new CreateApiKeyBody(name, [ApiKeyScopes.TournamentsRead])), CancellationToken.None);

        IntegrationTestHarness.AssertFailure(tooLong, "api_keys.name_too_long");
        if (code is null)
        {
            Assert.True(result.IsSuccess);
            Assert.Single(h.ApiKeys.Rows);
        }
        else
        {
            IntegrationTestHarness.AssertFailure(result, code);
            Assert.Empty(h.ApiKeys.Rows);
        }
    }

    [Fact]
    public async Task Create_ActiveNameOfTheOrganization_AnyCase_IsTaken_UntilTheKeyIsRevoked()
    {
        var h = new IntegrationTestHarness();
        var (organizationId, _) = await h.AdminOfNewOrganizationAsync();
        var original = await h.CreateKeyAsync(organizationId, "WhatsApp bot", ApiKeyScopes.TournamentsRead);

        var taken = await h.CreateKey.Handle(
            new CreateApiKeyCommand(organizationId, new CreateApiKeyBody("whatsapp BOT", [ApiKeyScopes.TournamentsRead])), CancellationToken.None);
        await h.RevokeKey.Handle(new RevokeApiKeyCommand(organizationId, original.Id), CancellationToken.None);
        var reused = await h.CreateKey.Handle(
            new CreateApiKeyCommand(organizationId, new CreateApiKeyBody("WhatsApp bot", [ApiKeyScopes.TournamentsRead])), CancellationToken.None);

        IntegrationTestHarness.AssertFailure(taken, "api_keys.name_taken");
        Assert.True(reused.IsSuccess);
        Assert.Equal(2, h.ApiKeys.Rows.Count);
    }

    [Fact]
    public async Task Create_SameNameInAnotherOrganization_IsAllowed()
    {
        var h = new IntegrationTestHarness();
        var (organizationA, _) = await h.AdminOfNewOrganizationAsync("Org A");
        await h.CreateKeyAsync(organizationA, "Bot", ApiKeyScopes.TournamentsRead);
        var (organizationB, _) = await h.AdminOfNewOrganizationAsync("Org B");

        var created = await h.CreateKey.Handle(
            new CreateApiKeyCommand(organizationB, new CreateApiKeyBody("Bot", [ApiKeyScopes.TournamentsRead])), CancellationToken.None);

        Assert.True(created.IsSuccess);
    }

    public static TheoryData<string?[]?, string> InvalidScopes => new()
    {
        { null, "api_keys.scopes_required" },
        { [], "api_keys.scopes_required" },
        { ["tournaments:write"], "api_keys.invalid_scope" },
        { [ApiKeyScopes.TournamentsRead, "Results:Write"], "api_keys.invalid_scope" },
        { [ApiKeyScopes.TournamentsRead, null], "api_keys.invalid_scope" },
    };

    [Theory]
    [MemberData(nameof(InvalidScopes))]
    public async Task Create_Scopes_AreLimitedToTheKnownSet(string?[]? scopes, string code)
    {
        var h = new IntegrationTestHarness();
        var (organizationId, _) = await h.AdminOfNewOrganizationAsync();

        var result = await h.CreateKey.Handle(
            new CreateApiKeyCommand(organizationId, new CreateApiKeyBody("Bot", scopes)), CancellationToken.None);

        IntegrationTestHarness.AssertFailure(result, code);
        Assert.Empty(h.ApiKeys.Rows);
    }

    [Fact]
    public async Task Create_RepeatedScopes_AreStoredOnceInCanonicalOrder()
    {
        var h = new IntegrationTestHarness();
        var (organizationId, _) = await h.AdminOfNewOrganizationAsync();

        var created = await h.CreateKeyAsync(
            organizationId, "Bot", ApiKeyScopes.TournamentsRead, ApiKeyScopes.ResultsWrite, ApiKeyScopes.TournamentsRead);

        Assert.Equal([ApiKeyScopes.ResultsWrite, ApiKeyScopes.TournamentsRead], created.Scopes);
        Assert.Equal(created.Scopes, h.ApiKeys.Rows[0].Scopes);
    }

    [Fact]
    public async Task Revoke_SetsTheRevocationTime_AndIsIdempotent()
    {
        var h = new IntegrationTestHarness();
        var (organizationId, _) = await h.AdminOfNewOrganizationAsync();
        var created = await h.CreateKeyAsync(organizationId, "Bot", ApiKeyScopes.TournamentsRead);
        h.Clock.UtcNow = IntegrationTestHarness.Now.AddHours(1);

        var first = await h.RevokeKey.Handle(new RevokeApiKeyCommand(organizationId, created.Id), CancellationToken.None);
        h.Clock.UtcNow = IntegrationTestHarness.Now.AddHours(2);
        var second = await h.RevokeKey.Handle(new RevokeApiKeyCommand(organizationId, created.Id), CancellationToken.None);

        Assert.True(first.IsSuccess);
        Assert.True(second.IsSuccess);
        Assert.Equal(IntegrationTestHarness.Now.AddHours(1), h.ApiKeys.Rows[0].RevokedAtUtc);
        var listed = await h.ListKeys.Handle(new ListApiKeysQuery(organizationId), CancellationToken.None);
        Assert.Equal(IntegrationTestHarness.Now.AddHours(1), Assert.Single(listed.Value.Items).RevokedAtUtc);
    }

    [Fact]
    public async Task Revoke_UnknownKeyOrAKeyOfAnotherOrganization_IsNotFoundWithoutRevoking()
    {
        var h = new IntegrationTestHarness();
        var (organizationA, _) = await h.AdminOfNewOrganizationAsync("Org A");
        var keyOfA = await h.CreateKeyAsync(organizationA, "Bot", ApiKeyScopes.TournamentsRead);
        var tenantOfA = (await h.Draw.Tournaments.Users.Organizations.GetByIdAsync(new(organizationA)))!.TenantId;
        var siblingOrganization = await h.Draw.Tournaments.Users.SeedOrganizationAsync(tenantOfA, "Org A2");

        var unknown = await h.RevokeKey.Handle(new RevokeApiKeyCommand(organizationA, Guid.NewGuid()), CancellationToken.None);
        var otherOrganization = await h.RevokeKey.Handle(
            new RevokeApiKeyCommand(siblingOrganization.Id.Value, keyOfA.Id), CancellationToken.None);

        Assert.Equal("api_keys.not_found", unknown.Error.Code);
        Assert.Equal("api_keys.not_found", otherOrganization.Error.Code);
        Assert.Null(h.ApiKeys.Rows[0].RevokedAtUtc);
    }

    [Fact]
    public async Task EveryUseCase_AnotherTenantsOrganization_IsForbiddenWithoutWriting()
    {
        var h = new IntegrationTestHarness();
        var (foreignOrganization, _) = await h.AdminOfNewOrganizationAsync("Foreign");
        var foreignKey = await h.CreateKeyAsync(foreignOrganization, "Bot", ApiKeyScopes.TournamentsRead);
        await h.AdminOfNewOrganizationAsync("Mine");

        var create = await h.CreateKey.Handle(
            new CreateApiKeyCommand(foreignOrganization, new CreateApiKeyBody("Other", [ApiKeyScopes.TournamentsRead])), CancellationToken.None);
        var list = await h.ListKeys.Handle(new ListApiKeysQuery(foreignOrganization), CancellationToken.None);
        var revoke = await h.RevokeKey.Handle(new RevokeApiKeyCommand(foreignOrganization, foreignKey.Id), CancellationToken.None);

        Assert.Equal(AdminTournamentErrors.Forbidden, create.Error);
        Assert.Equal(AdminTournamentErrors.Forbidden, list.Error);
        Assert.Equal(AdminTournamentErrors.Forbidden, revoke.Error);
        Assert.Single(h.ApiKeys.Rows);
        Assert.Null(h.ApiKeys.Rows[0].RevokedAtUtc);
    }

    [Fact]
    public async Task SystemAdmin_ManagesTheKeysOfAnyOrganization()
    {
        var h = new IntegrationTestHarness();
        var (organizationId, _) = await h.AdminOfNewOrganizationAsync();
        var systemAdmin = await h.Draw.Tournaments.Users.SeedUserAsync(UserRole.SystemAdmin, null, "root@zonarhub.dev", "Root");
        h.Draw.Tournaments.Users.CurrentUser.Authenticate(systemAdmin.Id.Value, systemAdmin.Email);

        var created = await h.CreateKeyAsync(organizationId, "Bot", ApiKeyScopes.TournamentsRead);

        Assert.Equal(systemAdmin.Id.Value, h.ApiKeys.Rows.Single(row => row.Id == created.Id).CreatedByUserId);
    }
}
