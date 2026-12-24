using Microsoft.EntityFrameworkCore;
using ZonarHub.Application.Abstractions;
using ZonarHub.Application.Features.ApiKeys;
using ZonarHub.Infrastructure.Persistence.Relational;
using ZonarHub.Infrastructure.Persistence.Relational.PostgreSql;
using ZonarHub.Infrastructure.Persistence.Relational.Repositories.Integrations;

namespace ZonarHub.Tests.Infrastructure.Persistence.Relational.Repositories.Integrations;

/// <summary>
/// EF Core stores of the integration API (T2): <c>organization_api_keys</c> (hash only, active name unique per
/// organization in any case, idempotent revocation, throttled last use) and <c>integration_idempotency_records</c>
/// (reserve, complete, replay, mismatch, expiry and release).
/// </summary>
[Collection(PostgreSqlCollection.Name)]
public sealed class IntegrationStoresTests(PostgreSqlFixture fixture)
{
    private static readonly DateTime Now = new(2026, 12, 23, 12, 0, 0, DateTimeKind.Utc);

    // ---- API keys ----

    [Fact]
    public async Task ApiKeys_AddThenRead_RoundTripsEveryColumn()
    {
        var db = await fixture.DatabaseForAsync(GetType());
        var organization = await OrganizationAsync(db);
        var key = Key(organization, "Bot");
        await using var context = PostgreSqlFixture.CreateContext(db);

        var added = await Keys(context).AddAsync(key);
        var byId = await Keys(context).GetByIdAsync(organization, key.Id);
        var byPrefix = await Keys(context).FindByPrefixAsync(key.Prefix);
        var listed = await Keys(context).ListByOrganizationAsync(organization);

        Assert.Equal(Shape(key), Shape(added));
        Assert.Equal(Shape(key), Shape(byId!));
        Assert.Equal(Shape(key), Shape(byPrefix!));
        Assert.Equal([key.Id], listed.Select(k => k.Id));
        Assert.Empty(context.ChangeTracker.Entries());
        var row = await context.OrganizationApiKeys.AsNoTracking().SingleAsync(r => r.Id == key.Id);
        Assert.Equal(("bot", key.SecretHash), (row.ActiveNameNormalized, row.SecretHash));
    }

    [Fact]
    public async Task ApiKeys_AKeyOfAnotherOrganization_IsReportedAsMissing()
    {
        var db = await fixture.DatabaseForAsync(GetType());
        var organization = await OrganizationAsync(db);
        var other = await OrganizationAsync(db);
        var key = Key(organization, "Bot");
        await using var context = PostgreSqlFixture.CreateContext(db);
        await Keys(context).AddAsync(key);

        Assert.Null(await Keys(context).GetByIdAsync(other, key.Id));
        Assert.Null(await Keys(context).RevokeAsync(other, key.Id, Now));
        Assert.Empty(await Keys(context).ListByOrganizationAsync(other));
        Assert.Null((await Keys(context).GetByIdAsync(organization, key.Id))!.RevokedAtUtc);
    }

    [Fact]
    public async Task ApiKeys_ActiveNameAnyCase_IsTaken_UntilRevoked()
    {
        var db = await fixture.DatabaseForAsync(GetType());
        var organization = await OrganizationAsync(db);
        var original = Key(organization, "WhatsApp");
        await using (var context = PostgreSqlFixture.CreateContext(db))
            await Keys(context).AddAsync(original);

        await using (var context = PostgreSqlFixture.CreateContext(db))
        {
            var refused = await Assert.ThrowsAsync<PersistenceConflictException>(() => Keys(context).AddAsync(Key(organization, "whatsapp")));
            Assert.Equal(ApiKeyErrors.NameTaken, refused.Error);
            Assert.Empty(context.ChangeTracker.Entries());
        }

        await using (var context = PostgreSqlFixture.CreateContext(db))
        {
            var revoked = await Keys(context).RevokeAsync(organization, original.Id, Now.AddHours(1));
            var again = await Keys(context).RevokeAsync(organization, original.Id, Now.AddHours(2));
            var reused = await Keys(context).AddAsync(Key(organization, "WHATSAPP"));

            Assert.Equal(Now.AddHours(1), revoked!.RevokedAtUtc);
            Assert.Equal(Now.AddHours(1), again!.RevokedAtUtc);
            Assert.Equal("WHATSAPP", reused.Name);
            var row = await context.OrganizationApiKeys.AsNoTracking().SingleAsync(r => r.Id == original.Id);
            Assert.Null(row.ActiveNameNormalized);
        }
    }

    [Fact]
    public async Task ApiKeys_TouchLastUsed_WritesOnlyWhenOlderThanTheThreshold()
    {
        var db = await fixture.DatabaseForAsync(GetType());
        var organization = await OrganizationAsync(db);
        var key = Key(organization, "Bot");
        await using var context = PostgreSqlFixture.CreateContext(db);
        await Keys(context).AddAsync(key);

        await Keys(context).TouchLastUsedAsync(key.Id, Now, Now.AddMinutes(-1));
        await Keys(context).TouchLastUsedAsync(key.Id, Now.AddSeconds(30), Now.AddSeconds(-30));
        var afterSecond = (await Keys(context).GetByIdAsync(organization, key.Id))!.LastUsedAtUtc;
        await Keys(context).TouchLastUsedAsync(key.Id, Now.AddMinutes(2), Now.AddMinutes(1));

        Assert.Equal(Now, afterSecond);
        Assert.Equal(Now.AddMinutes(2), (await Keys(context).GetByIdAsync(organization, key.Id))!.LastUsedAtUtc);
    }

    // ---- Idempotency ----

    [Fact]
    public async Task Idempotency_ReserveCompleteReplayAndMismatch()
    {
        var db = await fixture.DatabaseForAsync(GetType());
        var apiKey = await StoredKeyAsync(db);
        var request = Request(apiKey, "k-1", "hash-a");
        await using var context = PostgreSqlFixture.CreateContext(db);

        var reserved = await Store(context).ReserveAsync(request);
        var inProgress = await Store(context).ReserveAsync(request with { NowUtc = Now.AddSeconds(5) });
        await Store(context).CompleteAsync(apiKey, "k-1", 200, "{\"ok\":true}");
        var replay = await Store(context).ReserveAsync(request with { NowUtc = Now.AddHours(23) });
        var mismatch = await Store(context).ReserveAsync(Request(apiKey, "k-1", "hash-b"));

        Assert.Equal(IdempotencyOutcome.Reserved, reserved.Outcome);
        Assert.Equal(IdempotencyOutcome.InProgress, inProgress.Outcome);
        Assert.Equal(new IdempotencyReservation(IdempotencyOutcome.Replay, 200, "{\"ok\":true}"), replay);
        Assert.Equal(IdempotencyOutcome.Mismatch, mismatch.Outcome);
        Assert.Empty(context.ChangeTracker.Entries());
        var row = await context.IntegrationIdempotencyRecords.AsNoTracking().SingleAsync(r => r.ApiKeyId == apiKey);
        Assert.Equal((Now, Now.AddDays(1)), (row.CreatedAtUtc, row.ExpiresAtUtc));
    }

    [Fact]
    public async Task Idempotency_ExpiredRecordOrStalePendingReservation_IsReservedAgain()
    {
        var db = await fixture.DatabaseForAsync(GetType());
        var apiKey = await StoredKeyAsync(db);
        await using var context = PostgreSqlFixture.CreateContext(db);
        await Store(context).ReserveAsync(Request(apiKey, "done", "hash-a"));
        await Store(context).CompleteAsync(apiKey, "done", 200, "{}");
        await Store(context).ReserveAsync(Request(apiKey, "stuck", "hash-a"));

        var afterExpiry = await Store(context).ReserveAsync(Request(apiKey, "done", "hash-b", Now.AddDays(1)));
        var takeover = await Store(context).ReserveAsync(Request(apiKey, "stuck", "hash-a", Now.AddMinutes(3)));

        Assert.Equal(IdempotencyOutcome.Reserved, afterExpiry.Outcome);
        Assert.Equal(IdempotencyOutcome.Reserved, takeover.Outcome);
        var rows = await context.IntegrationIdempotencyRecords.AsNoTracking()
            .Where(r => r.ApiKeyId == apiKey)
            .OrderBy(r => r.IdempotencyKey)
            .ToListAsync();
        Assert.Equal(
            [("done", "hash-b", (int?)null, Now.AddDays(1)), ("stuck", "hash-a", null, Now.AddMinutes(3))],
            rows.Select(r => (r.IdempotencyKey, r.RequestHash, r.StatusCode, r.CreatedAtUtc)));
    }

    [Fact]
    public async Task Idempotency_Release_RemovesThePendingReservation_AndKeysArePerApiKey()
    {
        var db = await fixture.DatabaseForAsync(GetType());
        var apiKey = await StoredKeyAsync(db);
        var otherKey = await StoredKeyAsync(db);
        await using var context = PostgreSqlFixture.CreateContext(db);
        await Store(context).ReserveAsync(Request(apiKey, "k-1", "hash-a"));

        var otherApiKey = await Store(context).ReserveAsync(Request(otherKey, "k-1", "hash-b"));
        await Store(context).ReleaseAsync(apiKey, "k-1");
        var again = await Store(context).ReserveAsync(Request(apiKey, "k-1", "hash-c"));

        Assert.Equal(IdempotencyOutcome.Reserved, otherApiKey.Outcome);
        Assert.Equal(IdempotencyOutcome.Reserved, again.Outcome);
    }

    [Fact]
    public async Task Idempotency_ConcurrentReservation_OnlyOneWins()
    {
        var db = await fixture.DatabaseForAsync(GetType());
        var apiKey = await StoredKeyAsync(db);
        await using var first = PostgreSqlFixture.CreateContext(db);
        await using var second = PostgreSqlFixture.CreateContext(db);

        var outcomes = await Task.WhenAll(
            Store(first).ReserveAsync(Request(apiKey, "race", "hash-a")),
            Store(second).ReserveAsync(Request(apiKey, "race", "hash-a")));

        Assert.Equal(
            [IdempotencyOutcome.Reserved, IdempotencyOutcome.InProgress],
            outcomes.Select(o => o.Outcome).OrderBy(o => o));
    }

    // ---- Helpers ----

    private static ApiKeyRepository Keys(ZonarHubDbContext context) => new(context, new NpgsqlDatabaseErrorClassifier());

    private static IntegrationIdempotencyStore Store(ZonarHubDbContext context) => new(context, new NpgsqlDatabaseErrorClassifier());

    private static IdempotencyRequest Request(Guid apiKeyId, string key, string hash, DateTime? now = null)
    {
        var at = now ?? Now;
        return new IdempotencyRequest(apiKeyId, key, hash, at, at.AddDays(1), at.AddMinutes(-2));
    }

    private static ApiKeyRecord Key(Guid organizationId, string name)
    {
        var generated = ApiKeyToken.Generate();
        return new ApiKeyRecord(
            Guid.NewGuid(), organizationId, name, generated.Prefix, ApiKeyToken.Hash(generated.Key),
            [ApiKeyScopes.ResultsWrite, ApiKeyScopes.TournamentsRead], Guid.NewGuid(), Now, null, null);
    }

    private static object Shape(ApiKeyRecord key) => (
        key.Id, key.OrganizationId, key.Name, key.Prefix, key.SecretHash, string.Join(' ', key.Scopes), key.CreatedByUserId,
        key.CreatedAtUtc, key.LastUsedAtUtc, key.RevokedAtUtc);

    private static async Task<Guid> OrganizationAsync(string db)
    {
        var organization = TestRows.Organization();
        await using var context = PostgreSqlFixture.CreateContext(db);
        context.Add(organization);
        await context.SaveChangesAsync();
        return organization.Id;
    }

    private static async Task<Guid> StoredKeyAsync(string db)
    {
        var key = Key(await OrganizationAsync(db), "Bot");
        await using var context = PostgreSqlFixture.CreateContext(db);
        await Keys(context).AddAsync(key);
        return key.Id;
    }
}
