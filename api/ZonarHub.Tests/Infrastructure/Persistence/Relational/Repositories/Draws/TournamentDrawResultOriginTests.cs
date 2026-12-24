using ZonarHub.Application.Abstractions;
using static ZonarHub.Tests.Infrastructure.Persistence.Relational.Repositories.Draws.DrawStore;

namespace ZonarHub.Tests.Infrastructure.Persistence.Relational.Repositories.Draws;

/// <summary>
/// The origin of a recorded result (T2): who recorded it (admin user or API key), through which channel, with the
/// external reference and reporter, stored on the result row and read back with the draw; replacing the result replaces
/// its origin.
/// </summary>
[Collection(PostgreSqlCollection.Name)]
public sealed class TournamentDrawResultOriginTests(PostgreSqlFixture fixture) : IAsyncLifetime
{
    private DrawStore _store = null!;

    public async Task InitializeAsync() => _store = await CreateAsync(fixture, GetType());

    public async Task DisposeAsync() => await _store.DisposeAsync();

    [Fact]
    public async Task UpsertResult_StoresTheOrigin_AndTheReadReturnsIt()
    {
        var (tournamentId, organizationId) = await _store.AddTournamentAsync();
        var draw = await _store.Repository().SaveDraftAsync(Draft(tournamentId, organizationId, Knockout4()), expected: null);
        var apiKeyId = Guid.NewGuid();
        var origin = new MatchResultOrigin("whatsapp", null, apiKeyId, "wamid.123", "Juan");

        var recorded = await _store.Repository().UpsertResultAsync(draw.Version, Decided("KO-R1-M1"), null, origin);

        Assert.Equal(origin, recorded.Result.Origin);
        var row = Assert.Single(await _store.ResultRowsAsync(draw.Id));
        Assert.Equal(("whatsapp", (Guid?)null, (Guid?)apiKeyId, "wamid.123", "Juan"),
            (row.OriginChannel, row.OriginUserId, row.OriginApiKeyId, row.OriginReference, row.OriginReportedBy));
        Assert.Equal(origin, (await _store.Repository().GetByTournamentIdAsync(tournamentId))!.Results.Single().Origin);
    }

    [Fact]
    public async Task UpsertResult_Replacing_ReplacesTheOrigin_AndNoOriginStoresNone()
    {
        var (tournamentId, organizationId) = await _store.AddTournamentAsync();
        var draw = await _store.Repository().SaveDraftAsync(Draft(tournamentId, organizationId, Knockout4()), expected: null);
        var userId = Guid.NewGuid();
        var first = await _store.Repository().UpsertResultAsync(
            draw.Version, Decided("KO-R1-M1"), null, new MatchResultOrigin("api", null, Guid.NewGuid(), "ref"));

        await _store.Repository().UpsertResultAsync(
            draw.Version with { Revision = first.Revision }, Decided("KO-R1-M1"), null, new MatchResultOrigin("admin", userId));
        var noOrigin = await _store.Repository().UpsertResultAsync(
            draw.Version with { Revision = first.Revision + 1 }, Decided("KO-R1-M2"), null);

        var rows = await _store.ResultRowsAsync(draw.Id);
        Assert.Equal(
            [("KO-R1-M1", "admin", (Guid?)userId, (Guid?)null, (string?)null), ("KO-R1-M2", null, null, null, null)],
            rows.Select(r => (r.MatchId, r.OriginChannel, r.OriginUserId, r.OriginApiKeyId, r.OriginReference)));
        Assert.Null(noOrigin.Result.Origin);
    }

    [Fact]
    public async Task PublishedRead_NeverCarriesTheOrigin()
    {
        var (tournamentId, organizationId) = await _store.AddTournamentAsync();
        var draw = await _store.Repository().SaveDraftAsync(Draft(tournamentId, organizationId, Knockout4()), expected: null);
        var recorded = await _store.Repository().UpsertResultAsync(
            draw.Version, Decided("KO-R1-M1"), null, new MatchResultOrigin("whatsapp", null, Guid.NewGuid(), "ref", "Juan"));
        await _store.Repository().SetStatusAsync(draw.Version with { Revision = recorded.Revision }, TournamentDrawStatus.Published);

        var published = await _store.Repository().GetPublishedByTournamentIdAsync(tournamentId);

        Assert.Null(Assert.Single(published!.Results).Origin);
    }
}
