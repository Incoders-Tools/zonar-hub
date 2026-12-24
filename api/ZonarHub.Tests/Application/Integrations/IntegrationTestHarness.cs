using ZonarHub.Application.Abstractions;
using ZonarHub.Application.Features.ApiKeys;
using ZonarHub.Application.Features.Integrations;
using ZonarHub.Domain.Common;
using ZonarHub.Domain.Sports;
using ZonarHub.Domain.Users;
using ZonarHub.Infrastructure.Persistence.InMemory;
using ZonarHub.Tests.Application.TournamentDraws;
using ZonarHub.Tests.Common;

namespace ZonarHub.Tests.Application.Integrations;

/// <summary>
/// Wires the real API key and integration handlers to the draw test harness (users, organizations, tournaments, draws,
/// courts) and in-memory API key and idempotency stores.
/// </summary>
internal sealed class IntegrationTestHarness
{
    public static readonly DateTime Now = TournamentDrawsTestHarness.Now;

    public IntegrationTestHarness()
    {
        Draw = new TournamentDrawsTestHarness();
        Clock = new TestClock(Now);
        ApiKeys = new InMemoryApiKeyRepository();
        Idempotency = new InMemoryIdempotencyStore();
        SportStore = new InMemorySportStore();
        Modalities = new StubTournamentModalityRepository();
        var users = Draw.Tournaments.Users;
        CreateKey = new CreateApiKeyHandler(users.CurrentUser, users.Users, users.Organizations, ApiKeys, Clock);
        ListKeys = new ListApiKeysHandler(users.CurrentUser, users.Users, users.Organizations, ApiKeys);
        RevokeKey = new RevokeApiKeyHandler(users.CurrentUser, users.Users, users.Organizations, ApiKeys, Clock);
        Authenticator = new ApiKeyAuthenticator(ApiKeys, Clock);
        ListTournaments = new ListIntegrationTournamentsHandler(
            Draw.Tournaments.Tournaments, new InMemorySportRepository(SportStore), Modalities);
        ListMatches = new ListIntegrationMatchesHandler(Draw.Tournaments.Tournaments, Draw.Draws);
        Record = new RecordIntegrationMatchResultHandler(
            Draw.Tournaments.Tournaments, Draw.Draws, Draw.Courts, Draw.Complexes, Idempotency, Clock);
    }

    public TournamentDrawsTestHarness Draw { get; }
    public TestClock Clock { get; }
    public InMemoryApiKeyRepository ApiKeys { get; }
    public InMemoryIdempotencyStore Idempotency { get; }
    public InMemorySportStore SportStore { get; }
    public StubTournamentModalityRepository Modalities { get; }
    public CreateApiKeyHandler CreateKey { get; }
    public ListApiKeysHandler ListKeys { get; }
    public RevokeApiKeyHandler RevokeKey { get; }
    public ApiKeyAuthenticator Authenticator { get; }
    public ListIntegrationTournamentsHandler ListTournaments { get; }
    public ListIntegrationMatchesHandler ListMatches { get; }
    public RecordIntegrationMatchResultHandler Record { get; }

    /// <summary>An organization of a new tenant, with an authenticated admin of that tenant as the caller.</summary>
    public async Task<(Guid OrganizationId, User Admin)> AdminOfNewOrganizationAsync(string name = "Org A")
    {
        var tenant = Guid.NewGuid();
        var organization = await Draw.Tournaments.Users.SeedOrganizationAsync(tenant, name);
        var admin = await Draw.Tournaments.Users.SeedUserAsync(UserRole.Admin, tenant, $"{Guid.NewGuid():N}@zonarhub.dev", "Ana Admin");
        Draw.Tournaments.Users.CurrentUser.Authenticate(admin.Id.Value, admin.Email);
        return (organization.Id.Value, admin);
    }

    /// <summary>Creates a key of the organization through the admin use case and returns its full value.</summary>
    public async Task<CreatedApiKeyResponse> CreateKeyAsync(Guid organizationId, string name, params string[] scopes)
    {
        var created = await CreateKey.Handle(
            new CreateApiKeyCommand(organizationId, new CreateApiKeyBody(name, scopes)), CancellationToken.None);
        Assert.True(created.IsSuccess, created.IsFailure ? created.Error.Code : null);
        return created.Value;
    }

    /// <summary>The integration caller of an existing key.</summary>
    public static IntegrationCaller Caller(CreatedApiKeyResponse key, Guid organizationId) => new(key.Id, organizationId);

    /// <summary>A padel sport stored in the sports catalog.</summary>
    public Sport SeedSport(string key = "padel")
    {
        var sport = Sport.Reconstitute(new SportId(Guid.NewGuid()), "Padel", key, "padel", SportIconSource.Unicode, null, 1, true, Now, Now);
        SportStore.Data[sport.Id] = sport;
        return sport;
    }

    /// <summary>Asserts a failed result with this error code.</summary>
    public static void AssertFailure<T>(Result<T> result, string code)
    {
        Assert.True(result.IsFailure);
        Assert.Equal(code, result.Error.Code);
    }
}

/// <summary>
/// List-backed <see cref="IApiKeyRepository"/> with the store's rules: the active name is unique per organization (any
/// case), a key of another organization is reported as missing, revocation keeps its first time and the last use is
/// written only when older than the given threshold.
/// </summary>
internal sealed class InMemoryApiKeyRepository : IApiKeyRepository
{
    private readonly List<ApiKeyRecord> _rows = [];

    public IReadOnlyList<ApiKeyRecord> Rows => _rows;

    /// <summary>Every last-use write that changed a row.</summary>
    public List<(Guid Id, DateTime At)> Touches { get; } = [];

    public Task<ApiKeyRecord> AddAsync(ApiKeyRecord apiKey, CancellationToken cancellationToken = default)
    {
        if (_rows.Any(row => row.OrganizationId == apiKey.OrganizationId
                && row.RevokedAtUtc is null
                && string.Equals(row.Name, apiKey.Name, StringComparison.OrdinalIgnoreCase)))
            throw new PersistenceConflictException(ApiKeyErrors.NameTaken);

        _rows.Add(apiKey);
        return Task.FromResult(apiKey);
    }

    public Task<IReadOnlyList<ApiKeyRecord>> ListByOrganizationAsync(Guid organizationId, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<ApiKeyRecord>>(_rows
            .Where(row => row.OrganizationId == organizationId)
            .OrderByDescending(row => row.CreatedAtUtc)
            .ThenBy(row => row.Name, StringComparer.Ordinal)
            .ToList());

    public Task<ApiKeyRecord?> GetByIdAsync(Guid organizationId, Guid id, CancellationToken cancellationToken = default) =>
        Task.FromResult(_rows.SingleOrDefault(row => row.Id == id && row.OrganizationId == organizationId));

    public Task<ApiKeyRecord?> FindByPrefixAsync(string prefix, CancellationToken cancellationToken = default) =>
        Task.FromResult(_rows.SingleOrDefault(row => string.Equals(row.Prefix, prefix, StringComparison.Ordinal)));

    public Task<ApiKeyRecord?> RevokeAsync(Guid organizationId, Guid id, DateTime nowUtc, CancellationToken cancellationToken = default)
    {
        var index = _rows.FindIndex(row => row.Id == id && row.OrganizationId == organizationId);
        if (index < 0)
            return Task.FromResult<ApiKeyRecord?>(null);

        _rows[index] = _rows[index] with { RevokedAtUtc = _rows[index].RevokedAtUtc ?? nowUtc };
        return Task.FromResult<ApiKeyRecord?>(_rows[index]);
    }

    public Task TouchLastUsedAsync(Guid id, DateTime nowUtc, DateTime staleBeforeUtc, CancellationToken cancellationToken = default)
    {
        var index = _rows.FindIndex(row => row.Id == id);
        if (index >= 0 && (_rows[index].LastUsedAtUtc is not { } last || last < staleBeforeUtc))
        {
            _rows[index] = _rows[index] with { LastUsedAtUtc = nowUtc };
            Touches.Add((id, nowUtc));
        }

        return Task.CompletedTask;
    }
}

/// <summary>Map-backed <see cref="IIntegrationIdempotencyStore"/> that applies <see cref="IdempotencyRules"/>.</summary>
internal sealed class InMemoryIdempotencyStore : IIntegrationIdempotencyStore
{
    private readonly Dictionary<(Guid, string), IdempotencyRecord> _records = [];

    public IReadOnlyCollection<IdempotencyRecord> Records => _records.Values;

    public Task<IdempotencyReservation> ReserveAsync(IdempotencyRequest request, CancellationToken cancellationToken = default)
    {
        _records.TryGetValue((request.ApiKeyId, request.Key), out var existing);
        var reservation = IdempotencyRules.Evaluate(existing, request);
        if (reservation.Outcome == IdempotencyOutcome.Reserved)
            _records[(request.ApiKeyId, request.Key)] = IdempotencyRules.Pending(request);

        return Task.FromResult(reservation);
    }

    public Task CompleteAsync(Guid apiKeyId, string key, int statusCode, string responseJson, CancellationToken cancellationToken = default)
    {
        var record = _records[(apiKeyId, key)];
        _records[(apiKeyId, key)] = record with { StatusCode = statusCode, ResponseJson = responseJson };
        return Task.CompletedTask;
    }

    public Task ReleaseAsync(Guid apiKeyId, string key, CancellationToken cancellationToken = default)
    {
        _records.Remove((apiKeyId, key));
        return Task.CompletedTask;
    }
}

/// <summary>Modalities by id; nothing else is used by the integration API.</summary>
internal sealed class StubTournamentModalityRepository : ITournamentModalityRepository
{
    public Dictionary<Guid, TournamentModalityDto> Items { get; } = [];

    public Task<TournamentModalityDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        Task.FromResult(Items.GetValueOrDefault(id));

    public Task<IReadOnlyList<TournamentModalityDto>> GetAllAsync(bool includeInactive, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public Task<IReadOnlyList<TournamentModalityDto>> GetAllActiveAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<TournamentModalityDto>>(Items.Values.ToList());

    public Task<TournamentModalityDto?> GetByKeyAsync(string key, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public Task<TournamentModalityDto> AddAsync(TournamentModalityDto modality, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public Task<TournamentModalityDto> UpdateAsync(TournamentModalityDto modality, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public Task DeleteAsync(Guid id, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();
}
