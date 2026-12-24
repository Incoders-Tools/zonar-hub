using System.Text.Json;
using ZonarHub.Application.Abstractions;
using ZonarHub.Application.Features.ApiKeys;
using ZonarHub.Application.Features.Integrations;
using ZonarHub.Application.Features.TournamentDraws;
using ZonarHub.Application.Features.TournamentDraws.Results;
using ZonarHub.Domain.Draws.Results;
using ZonarHub.Tests.Application.TournamentDraws;
using static ZonarHub.Tests.Application.TournamentDraws.TournamentDrawBodies;

namespace ZonarHub.Tests.Application.Integrations;

/// <summary>
/// Integration API v1 use cases (T2, S2): everything is limited to the key's organization, matches are listed from the
/// resolved draw with status and accent/case-insensitive participant filters, and a result is recorded through the same
/// rules as the admin endpoint, idempotently per key, with its origin stored.
/// </summary>
public class IntegrationApiHandlerTests
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    // ---- Tournaments ----

    [Fact]
    public async Task Tournaments_OfTheKeysOrganizationOnly_ActiveByDefault()
    {
        var h = new IntegrationTestHarness();
        var (organizationId, _) = await h.AdminOfNewOrganizationAsync();
        var key = await h.CreateKeyAsync(organizationId, "Bot", ApiKeyScopes.TournamentsRead);
        var sport = h.SeedSport();
        var modality = new TournamentModalityDto(Guid.NewGuid(), "Dobles", "Doubles", "Duplas", "doubles", 1, true);
        h.Modalities.Items[modality.Id] = modality;
        var open = await h.Draw.Tournaments.Tournaments.UpdateAsync(
            h.Draw.Tournaments.Tournaments.Seed(organizationId, "Open") with { SportId = sport.Id.Value, ModalityId = modality.Id, Status = "in_progress" });
        var finished = await h.Draw.Tournaments.Tournaments.UpdateAsync(
            h.Draw.Tournaments.Tournaments.Seed(organizationId, "Finished") with { Status = "finished" });
        var cancelled = await h.Draw.Tournaments.Tournaments.UpdateAsync(
            h.Draw.Tournaments.Tournaments.Seed(organizationId, "Cancelled") with { Status = "cancelled" });
        var inactive = await h.Draw.Tournaments.Tournaments.UpdateAsync(
            h.Draw.Tournaments.Tournaments.Seed(organizationId, "Inactive") with { IsActive = false });
        var (otherOrganization, _) = await h.AdminOfNewOrganizationAsync("Org B");
        h.Draw.Tournaments.Tournaments.Seed(otherOrganization, "Foreign");
        var caller = IntegrationTestHarness.Caller(key, organizationId);

        var active = await h.ListTournaments.Handle(new ListIntegrationTournamentsQuery(caller, null), CancellationToken.None);
        var explicitActive = await h.ListTournaments.Handle(new ListIntegrationTournamentsQuery(caller, "active"), CancellationToken.None);
        var all = await h.ListTournaments.Handle(new ListIntegrationTournamentsQuery(caller, "all"), CancellationToken.None);

        var item = Assert.Single(active.Value.Items);
        Assert.Equal(
            new IntegrationTournamentResponse(open.Id, "Open", open.StartDate, open.EndDate, "in_progress", "padel", "doubles"),
            item);
        Assert.Equal(active.Value.Items, explicitActive.Value.Items);
        Assert.Equal(
            new[] { open.Id, finished.Id, cancelled.Id, inactive.Id }.Order(),
            all.Value.Items.Select(t => t.Id).Order());
    }

    [Fact]
    public async Task Tournaments_UnknownStatusFilter_IsAValidationError()
    {
        var h = new IntegrationTestHarness();
        var (organizationId, _) = await h.AdminOfNewOrganizationAsync();
        var key = await h.CreateKeyAsync(organizationId, "Bot", ApiKeyScopes.TournamentsRead);

        var result = await h.ListTournaments.Handle(
            new ListIntegrationTournamentsQuery(IntegrationTestHarness.Caller(key, organizationId), "finished"), CancellationToken.None);

        IntegrationTestHarness.AssertFailure(result, "integrations.invalid_status_filter");
    }

    // ---- Matches ----

    [Fact]
    public async Task Matches_ListThePlayableMatchesWithRoundsParticipantsAndStatus()
    {
        var h = new IntegrationTestHarness();
        var (caller, tournament) = await TournamentWithDrawAsync(h, Knockout(4));
        var draw = await AdminDrawAsync(h, tournament.Id);
        var first = draw.Phases[0].Rounds[0].Matches[0];
        h.Draw.Draws.SeedResult(tournament.Id, HomeWin(first.Id));

        var result = await h.ListMatches.Handle(
            new ListIntegrationMatchesQuery(caller, tournament.Id, null, null), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(["KO-R1-M1", "KO-R1-M2", "KO-R2-M1"], result.Value.Items.Select(m => m.MatchId));
        var played = result.Value.Items[0];
        Assert.Equal(("semifinal", 1, 1, "played"), (played.RoundName, played.RoundOrder, played.Position, played.Status));
        Assert.Equal(["home", "away"], played.Participants.Select(p => p.Side));
        Assert.Equal(NameOf(draw, first.Home.ParticipantId!), played.Participants[0].Name);
        Assert.Equal("completed", played.Result!.Status);
        var final = result.Value.Items[2];
        Assert.Equal(("final", 2, 1, "pending"), (final.RoundName, final.RoundOrder, final.Position, final.Status));
        Assert.Equal([("home", NameOf(draw, first.Home.ParticipantId!))], final.Participants.Select(p => (p.Side, p.Name)));
        Assert.Null(final.Result);
    }

    [Theory]
    [InlineData("pending", new[] { "KO-R1-M2", "KO-R2-M1" })]
    [InlineData("played", new[] { "KO-R1-M1" })]
    [InlineData("all", new[] { "KO-R1-M1", "KO-R1-M2", "KO-R2-M1" })]
    [InlineData("PLAYED", new[] { "KO-R1-M1" })]
    public async Task Matches_StatusFilter(string status, string[] expected)
    {
        var h = new IntegrationTestHarness();
        var (caller, tournament) = await TournamentWithDrawAsync(h, Knockout(4));
        h.Draw.Draws.SeedResult(tournament.Id, HomeWin("KO-R1-M1"));
        h.Draw.Draws.SeedResult(tournament.Id, new MatchResult("KO-R1-M2", MatchStatus.InProgress, [new SetScore(3, 2)]));

        var result = await h.ListMatches.Handle(
            new ListIntegrationMatchesQuery(caller, tournament.Id, status, null), CancellationToken.None);

        Assert.Equal(expected, result.Value.Items.Select(m => m.MatchId));
    }

    [Fact]
    public async Task Matches_UnknownStatusFilter_IsAValidationError()
    {
        var h = new IntegrationTestHarness();
        var (caller, tournament) = await TournamentWithDrawAsync(h, Knockout(4));

        var result = await h.ListMatches.Handle(
            new ListIntegrationMatchesQuery(caller, tournament.Id, "scheduled", null), CancellationToken.None);

        IntegrationTestHarness.AssertFailure(result, "integrations.invalid_status_filter");
    }

    [Theory]
    [InlineData("jose perez")]
    [InlineData("JOSÉ")]
    [InlineData("  pérez ")]
    [InlineData("nunez")]
    public async Task Matches_ParticipantFilter_IgnoresCaseAndAccents_OnPairAndMemberNames(string participant)
    {
        var h = new IntegrationTestHarness();
        var body = Knockout(4) with
        {
            Participants =
            [
                new DrawParticipantBody("p1", "Pérez / Núñez", ["José Pérez", "Ana Núñez"]),
                new DrawParticipantBody("p2", "Gómez / Ruiz", ["Luis Gómez", "Eva Ruiz"]),
                new DrawParticipantBody("p3", "Díaz / Sosa", ["Mía Díaz", "Teo Sosa"]),
                new DrawParticipantBody("p4", "Vega / Paz", ["Leo Vega", "Ema Paz"]),
            ],
        };
        var (caller, tournament) = await TournamentWithDrawAsync(h, body);

        var result = await h.ListMatches.Handle(
            new ListIntegrationMatchesQuery(caller, tournament.Id, "all", participant), CancellationToken.None);

        var match = Assert.Single(result.Value.Items);
        Assert.Contains(match.Participants, p => p.Name == "Pérez / Núñez");
    }

    [Fact]
    public async Task Matches_ParticipantFilterWithoutMatches_IsAnEmptyList()
    {
        var h = new IntegrationTestHarness();
        var (caller, tournament) = await TournamentWithDrawAsync(h, Knockout(4));

        var result = await h.ListMatches.Handle(
            new ListIntegrationMatchesQuery(caller, tournament.Id, "all", "nobody"), CancellationToken.None);

        Assert.Empty(result.Value.Items);
    }

    [Fact]
    public async Task Matches_ByesAreNotListed()
    {
        var h = new IntegrationTestHarness();
        var (caller, tournament) = await TournamentWithDrawAsync(h, Knockout(3));
        var draw = await AdminDrawAsync(h, tournament.Id);
        var byes = draw.Phases.SelectMany(p => p.Rounds).SelectMany(r => r.Matches)
            .Where(m => m.Home.Kind == "bye" || m.Away.Kind == "bye")
            .Select(m => m.Id)
            .ToList();

        var result = await h.ListMatches.Handle(
            new ListIntegrationMatchesQuery(caller, tournament.Id, "all", null), CancellationToken.None);

        Assert.NotEmpty(byes);
        Assert.DoesNotContain(result.Value.Items, m => byes.Contains(m.MatchId));
    }

    [Fact]
    public async Task Matches_TournamentOfAnotherOrganizationOrUnknown_IsNotFound()
    {
        var h = new IntegrationTestHarness();
        var (callerA, _) = await TournamentWithDrawAsync(h, Knockout(4));
        var (_, foreign) = await TournamentWithDrawAsync(h, Knockout(4), "Org B");

        var otherOrganization = await h.ListMatches.Handle(
            new ListIntegrationMatchesQuery(callerA, foreign.Id, null, null), CancellationToken.None);
        var unknown = await h.ListMatches.Handle(
            new ListIntegrationMatchesQuery(callerA, Guid.NewGuid(), null, null), CancellationToken.None);

        IntegrationTestHarness.AssertFailure(otherOrganization, "integrations.tournament_not_found");
        IntegrationTestHarness.AssertFailure(unknown, "integrations.tournament_not_found");
    }

    [Fact]
    public async Task Matches_TournamentWithoutDraw_IsDrawNotFound()
    {
        var h = new IntegrationTestHarness();
        var (organizationId, _) = await h.AdminOfNewOrganizationAsync();
        var key = await h.CreateKeyAsync(organizationId, "Bot", ApiKeyScopes.TournamentsRead);
        var tournament = h.Draw.Tournaments.Tournaments.Seed(organizationId, "Open");

        var result = await h.ListMatches.Handle(
            new ListIntegrationMatchesQuery(IntegrationTestHarness.Caller(key, organizationId), tournament.Id, null, null), CancellationToken.None);

        IntegrationTestHarness.AssertFailure(result, "draws.not_found");
    }

    // ---- Result ----

    [Fact]
    public async Task Record_UpdatesTheProgression_AndReturnsTheMatchAndTheNextMatchItFeeds()
    {
        var h = new IntegrationTestHarness();
        var (caller, tournament) = await TournamentWithDrawAsync(h, Knockout(4));
        var draw = await AdminDrawAsync(h, tournament.Id);
        var first = draw.Phases[0].Rounds[0].Matches[0];

        var result = await h.Record.Handle(Command(caller, tournament.Id, "KO-R1-M1", "key-1", Body()), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.Error.Code : null);
        Assert.False(result.Value.Replayed);
        var response = result.Value.Response;
        Assert.Equal(("KO-R1-M1", "played", "home"), (response.Match.MatchId, response.Match.Status, response.Match.Result!.WinnerSide));
        Assert.Equal([new SetScoreBody(6, 4), new SetScoreBody(6, 3)], response.Match.Result.Sets.Select(s => new SetScoreBody(s.Home, s.Away)));
        Assert.NotNull(response.NextMatch);
        Assert.Equal(("KO-R2-M1", "pending"), (response.NextMatch.MatchId, response.NextMatch.Status));
        Assert.Equal([("home", NameOf(draw, first.Home.ParticipantId!))], response.NextMatch.Participants.Select(p => (p.Side, p.Name)));
        var updated = await AdminDrawAsync(h, tournament.Id);
        Assert.Equal(first.Home.ParticipantId, updated.Phases[0].Rounds[1].Matches[0].Home.ResolvedParticipantId);
        Assert.Equal(["result:KO-R1-M1"], h.Draw.Draws.Writes);
    }

    [Fact]
    public async Task Record_StoresTheOriginOfTheResult()
    {
        var h = new IntegrationTestHarness();
        var (caller, tournament) = await TournamentWithDrawAsync(h, Knockout(4));

        await h.Record.Handle(Command(caller, tournament.Id, "KO-R1-M1", "key-1", Body()), CancellationToken.None);

        var origin = Assert.Single(h.Draw.Draws.UpsertedOrigins);
        Assert.Equal(new MatchResultOrigin("whatsapp", null, caller.ApiKeyId, "wamid.123", "Juan (+54 9 11)"), origin);
        var stored = (await h.Draw.Draws.GetByTournamentIdAsync(tournament.Id))!.Results.Single();
        Assert.Equal(origin, stored.Origin);
    }

    [Fact]
    public async Task Record_FinalMatch_HasNoNextMatch()
    {
        var h = new IntegrationTestHarness();
        var (caller, tournament) = await TournamentWithDrawAsync(h, Knockout(4));
        h.Draw.Draws.SeedResult(tournament.Id, HomeWin("KO-R1-M1"));
        h.Draw.Draws.SeedResult(tournament.Id, HomeWin("KO-R1-M2"));

        var result = await h.Record.Handle(Command(caller, tournament.Id, "KO-R2-M1", "key-final", Body()), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Null(result.Value.Response.NextMatch);
        Assert.Contains("\"nextMatch\":null", JsonSerializer.Serialize(result.Value.Response, Web), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Record_SameKeyAndBody_ReplaysTheFirstResponseWithoutWritingAgain()
    {
        var h = new IntegrationTestHarness();
        var (caller, tournament) = await TournamentWithDrawAsync(h, Knockout(4));
        var first = await h.Record.Handle(Command(caller, tournament.Id, "KO-R1-M1", "key-1", Body()), CancellationToken.None);
        // The draw moves on after the first call; the replay still returns the first response.
        h.Draw.Draws.SeedResult(tournament.Id, HomeWin("KO-R1-M2"));

        var replay = await h.Record.Handle(Command(caller, tournament.Id, "KO-R1-M1", "key-1", Body()), CancellationToken.None);

        Assert.True(replay.IsSuccess);
        Assert.True(replay.Value.Replayed);
        Assert.Equal(JsonSerializer.Serialize(first.Value.Response, Web), JsonSerializer.Serialize(replay.Value.Response, Web));
        Assert.Equal(["result:KO-R1-M1"], h.Draw.Draws.Writes);
    }

    [Fact]
    public async Task Record_SameKeyWithAnotherBody_IsConflictWithoutWriting()
    {
        var h = new IntegrationTestHarness();
        var (caller, tournament) = await TournamentWithDrawAsync(h, Knockout(4));
        await h.Record.Handle(Command(caller, tournament.Id, "KO-R1-M1", "key-1", Body()), CancellationToken.None);

        var otherScore = await h.Record.Handle(
            Command(caller, tournament.Id, "KO-R1-M1", "key-1", Body() with { WinnerSide = "away", Sets = [new SetScoreBody(4, 6), new SetScoreBody(3, 6)] }),
            CancellationToken.None);
        var otherMatch = await h.Record.Handle(Command(caller, tournament.Id, "KO-R1-M2", "key-1", Body()), CancellationToken.None);
        var otherSource = await h.Record.Handle(
            Command(caller, tournament.Id, "KO-R1-M1", "key-1", Body() with { Source = new IntegrationResultSourceBody("api") }),
            CancellationToken.None);

        IntegrationTestHarness.AssertFailure(otherScore, "integrations.idempotency_key_reused");
        IntegrationTestHarness.AssertFailure(otherMatch, "integrations.idempotency_key_reused");
        IntegrationTestHarness.AssertFailure(otherSource, "integrations.idempotency_key_reused");
        Assert.Equal(["result:KO-R1-M1"], h.Draw.Draws.Writes);
    }

    [Fact]
    public async Task Record_KeysAreScopedPerApiKey()
    {
        var h = new IntegrationTestHarness();
        var (caller, tournament) = await TournamentWithDrawAsync(h, Knockout(4));
        var secondKey = await h.CreateKeyAsync(caller.OrganizationId, "Second bot", ApiKeyScopes.ResultsWrite);
        await h.Record.Handle(Command(caller, tournament.Id, "KO-R1-M1", "shared", Body()), CancellationToken.None);

        var result = await h.Record.Handle(
            Command(IntegrationTestHarness.Caller(secondKey, caller.OrganizationId), tournament.Id, "KO-R1-M2", "shared", Body()),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.False(result.Value.Replayed);
    }

    [Fact]
    public async Task Record_StoresTheIdempotencyRecordForAtLeastOneDay()
    {
        var h = new IntegrationTestHarness();
        var (caller, tournament) = await TournamentWithDrawAsync(h, Knockout(4));

        await h.Record.Handle(Command(caller, tournament.Id, "KO-R1-M1", "key-1", Body()), CancellationToken.None);

        var record = Assert.Single(h.Idempotency.Records);
        Assert.Equal((caller.ApiKeyId, "key-1", 200), (record.ApiKeyId, record.Key, record.StatusCode));
        Assert.True(record.ExpiresAtUtc - record.CreatedAtUtc >= TimeSpan.FromHours(24));
        Assert.Matches("^[0-9a-f]{64}$", record.RequestHash);
    }

    [Fact]
    public async Task Record_ARejectedResult_ReleasesTheKey_SoItCanBeRetried()
    {
        var h = new IntegrationTestHarness();
        var (caller, tournament) = await TournamentWithDrawAsync(h, Knockout(4));

        var rejected = await h.Record.Handle(
            Command(caller, tournament.Id, "KO-R1-M1", "key-1", Body() with { Sets = [new SetScoreBody(6, 6)] }), CancellationToken.None);
        var retried = await h.Record.Handle(Command(caller, tournament.Id, "KO-R1-M1", "key-1", Body()), CancellationToken.None);

        Assert.True(rejected.IsFailure);
        Assert.StartsWith("draws.results.", rejected.Error.Code, StringComparison.Ordinal);
        Assert.True(retried.IsSuccess);
        Assert.False(retried.Value.Replayed);
    }

    [Fact]
    public async Task Record_ARequestInProgressWithTheSameKey_IsConflict()
    {
        var h = new IntegrationTestHarness();
        var (caller, tournament) = await TournamentWithDrawAsync(h, Knockout(4));
        var command = Command(caller, tournament.Id, "KO-R1-M1", "key-1", Body());
        await h.Idempotency.ReserveAsync(new IdempotencyRequest(
            caller.ApiKeyId, "key-1", RecordIntegrationMatchResultHandler.RequestHash(command), IntegrationTestHarness.Now,
            IntegrationTestHarness.Now.AddDays(1), IntegrationTestHarness.Now.AddMinutes(-2)));

        var result = await h.Record.Handle(command, CancellationToken.None);

        IntegrationTestHarness.AssertFailure(result, "integrations.idempotency_in_progress");
        Assert.Empty(h.Draw.Draws.Writes);
    }

    [Theory]
    [InlineData(null, "integrations.idempotency_key_required")]
    [InlineData("", "integrations.idempotency_key_required")]
    [InlineData("   ", "integrations.idempotency_key_required")]
    [InlineData("has space", "integrations.idempotency_key_invalid")]
    [InlineData("ñandú", "integrations.idempotency_key_invalid")]
    public async Task Record_IdempotencyKey_IsRequiredAndPrintableAscii(string? key, string code)
    {
        var h = new IntegrationTestHarness();
        var (caller, tournament) = await TournamentWithDrawAsync(h, Knockout(4));

        var result = await h.Record.Handle(Command(caller, tournament.Id, "KO-R1-M1", key, Body()), CancellationToken.None);
        var tooLong = await h.Record.Handle(
            Command(caller, tournament.Id, "KO-R1-M1", new string('k', 256), Body()), CancellationToken.None);
        var longest = await h.Record.Handle(
            Command(caller, tournament.Id, "KO-R1-M1", new string('k', 255), Body()), CancellationToken.None);

        IntegrationTestHarness.AssertFailure(result, code);
        IntegrationTestHarness.AssertFailure(tooLong, "integrations.idempotency_key_invalid");
        Assert.True(longest.IsSuccess);
    }

    [Theory]
    [InlineData(null, "integrations.source_required")]
    [InlineData("sms", "integrations.invalid_source_channel")]
    [InlineData("admin", "integrations.invalid_source_channel")]
    [InlineData("WhatsApp", "integrations.invalid_source_channel")]
    public async Task Record_Source_IsRequiredWithAKnownChannel(string? channel, string code)
    {
        var h = new IntegrationTestHarness();
        var (caller, tournament) = await TournamentWithDrawAsync(h, Knockout(4));
        var body = Body() with { Source = channel is null ? null : new IntegrationResultSourceBody(channel) };

        var result = await h.Record.Handle(Command(caller, tournament.Id, "KO-R1-M1", "key-1", body), CancellationToken.None);

        IntegrationTestHarness.AssertFailure(result, code);
        Assert.Empty(h.Draw.Draws.Writes);
        Assert.Empty(h.Idempotency.Records);
    }

    [Theory]
    [InlineData("api")]
    [InlineData("audio")]
    [InlineData("other")]
    public async Task Record_EveryIntegrationChannel_IsAccepted(string channel)
    {
        var h = new IntegrationTestHarness();
        var (caller, tournament) = await TournamentWithDrawAsync(h, Knockout(4));

        var result = await h.Record.Handle(
            Command(caller, tournament.Id, "KO-R1-M1", "key-1", Body() with { Source = new IntegrationResultSourceBody(channel) }),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(channel, Assert.Single(h.Draw.Draws.UpsertedOrigins)!.Channel);
    }

    [Fact]
    public async Task Record_SourceTextLongerThanTwoHundredCharacters_IsRejected()
    {
        var h = new IntegrationTestHarness();
        var (caller, tournament) = await TournamentWithDrawAsync(h, Knockout(4));

        var reference = await h.Record.Handle(
            Command(caller, tournament.Id, "KO-R1-M1", "key-1", Body() with { Source = new IntegrationResultSourceBody("api", new string('r', 201)) }),
            CancellationToken.None);
        var reportedBy = await h.Record.Handle(
            Command(caller, tournament.Id, "KO-R1-M1", "key-1", Body() with { Source = new IntegrationResultSourceBody("api", null, new string('r', 201)) }),
            CancellationToken.None);

        IntegrationTestHarness.AssertFailure(reference, "integrations.source_too_long");
        IntegrationTestHarness.AssertFailure(reportedBy, "integrations.source_too_long");
        Assert.Empty(h.Draw.Draws.Writes);
    }

    [Fact]
    public async Task Record_TournamentOfAnotherOrganization_IsNotFoundWithoutWritingOrReserving()
    {
        var h = new IntegrationTestHarness();
        var (callerA, _) = await TournamentWithDrawAsync(h, Knockout(4));
        var (_, foreign) = await TournamentWithDrawAsync(h, Knockout(4), "Org B");

        var result = await h.Record.Handle(Command(callerA, foreign.Id, "KO-R1-M1", "key-1", Body()), CancellationToken.None);

        IntegrationTestHarness.AssertFailure(result, "integrations.tournament_not_found");
        Assert.Empty(h.Draw.Draws.Writes);
        Assert.Empty(h.Idempotency.Records);
    }

    [Fact]
    public async Task Record_UsesTheAdminResultRules_LockedByTheNextMatch()
    {
        var h = new IntegrationTestHarness();
        var (caller, tournament) = await TournamentWithDrawAsync(h, Knockout(4));
        h.Draw.Draws.SeedResult(tournament.Id, HomeWin("KO-R1-M1"));
        h.Draw.Draws.SeedResult(tournament.Id, HomeWin("KO-R1-M2"));
        h.Draw.Draws.SeedResult(tournament.Id, HomeWin("KO-R2-M1"));

        var result = await h.Record.Handle(Command(caller, tournament.Id, "KO-R1-M1", "key-1", Body()), CancellationToken.None);

        IntegrationTestHarness.AssertFailure(result, MatchResultErrors.LockedByNextMatch.Code);
        Assert.Empty(h.Draw.Draws.Writes);
    }

    // ---- Admin origin ----

    [Fact]
    public async Task AdminEndpoint_StoresTheAdminChannelAndTheUser()
    {
        var h = new TournamentDrawsTestHarness();
        var tournament = await h.OwnTournamentAsync();
        h.Draws.SeedDraft(tournament, Knockout(4));

        var result = await h.Record.Handle(new RecordMatchResultCommand(tournament.Id, "KO-R1-M1", Completed()), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var origin = Assert.Single(h.Draws.UpsertedOrigins);
        Assert.Equal(new MatchResultOrigin("admin", h.Tournaments.Users.CurrentUser.UserId), origin);
    }

    // ---- Helpers ----

    private static async Task<(IntegrationCaller Caller, TournamentAdminDto Tournament)> TournamentWithDrawAsync(
        IntegrationTestHarness h,
        TournamentDrawRequestBody draw,
        string organizationName = "Org A")
    {
        var (organizationId, _) = await h.AdminOfNewOrganizationAsync(organizationName);
        var key = await h.CreateKeyAsync(organizationId, "Bot", ApiKeyScopes.TournamentsRead, ApiKeyScopes.ResultsWrite);
        var tournament = h.Draw.Tournaments.Tournaments.Seed(organizationId, "Open");
        h.Draw.Draws.SeedDraft(tournament, draw);
        return (IntegrationTestHarness.Caller(key, organizationId), tournament);
    }

    private static async Task<TournamentDrawResponse> AdminDrawAsync(IntegrationTestHarness h, Guid tournamentId)
    {
        var snapshot = (await h.Draw.Draws.GetByTournamentIdAsync(tournamentId))!;
        return TournamentDrawScopeAccess.ToAdminResponse(snapshot);
    }

    private static string NameOf(TournamentDrawResponse draw, string participantId) =>
        draw.Participants.Single(p => p.Id == participantId).DisplayName;

    private static RecordIntegrationMatchResultCommand Command(
        IntegrationCaller caller,
        Guid tournamentId,
        string matchId,
        string? idempotencyKey,
        IntegrationMatchResultBody body) => new(caller, tournamentId, matchId, idempotencyKey, body);

    private static IntegrationMatchResultBody Body() => new(
        "completed",
        [new SetScoreBody(6, 4), new SetScoreBody(6, 3)],
        "home",
        Source: new IntegrationResultSourceBody("whatsapp", "wamid.123", "Juan (+54 9 11)"));

    private static MatchResult HomeWin(string matchId) =>
        new(matchId, MatchStatus.Completed, [new SetScore(6, 1), new SetScore(6, 2)], MatchSide.Home);
}

/// <summary>Exposes the admin draw JSON of a stored snapshot to the tests.</summary>
internal static class TournamentDrawScopeAccess
{
    public static TournamentDrawResponse ToAdminResponse(TournamentDrawSnapshot snapshot) =>
        TournamentDrawResponseMapper.ToResponse(
            DrawProgression.Resolve(snapshot.Draw.Structure, snapshot.Results.Select(r => r.Result).ToList(), snapshot.Draw.Scoring).Value,
            snapshot.Draw.Status,
            snapshot.Draw.PublishedAtUtc,
            snapshot.Draw.Options,
            TournamentDrawAudience.Admin);
}
