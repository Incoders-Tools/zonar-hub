using System.Text.Json;
using MediatR;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using ZonarHub.ApiService.Endpoints.Public;
using ZonarHub.Application.Abstractions;
using ZonarHub.Application.Features.PublicTournaments.GetDraw;
using ZonarHub.Application.Features.PublicTournaments.GetSchedule;
using ZonarHub.Application.Features.TournamentDraws;
using ZonarHub.Domain.Complexes;
using ZonarHub.Domain.Courts;
using ZonarHub.Domain.Draws;
using ZonarHub.Domain.Draws.Results;
using ZonarHub.Domain.Scheduling;
using ZonarHub.Tests.Application.PublicTournaments;
using static ZonarHub.Tests.Application.PublicTournaments.PublicTournamentsTestHarness;
using static ZonarHub.Tests.Application.TournamentDraws.TournamentDrawBodies;

namespace ZonarHub.Tests.Api.PublicTournaments;

/// <summary>
/// Public day, time and court of the matches (S5 of <c>match-scheduling.md</c>): the schedule list and the
/// <c>schedule</c> of each match in the public draw, only for a published draw of a showcase tournament.
/// </summary>
public sealed class PublicTournamentScheduleEndpointTests
{
    private const string Slug = "open-norte-abc123";
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);
    private static readonly DateOnly Day1 = new(2026, 11, 20);

    [Fact]
    public async Task GetSchedule_PublishedDraw_ListsTheEntriesByDateStartAndCourtName_WithNamesAndResults()
    {
        var h = new PublicTournamentsTestHarness();
        var (tournamentId, stored) = SeedPublished(h, Knockout(4));
        var (courtA, courtB) = (await SeedCourtAsync(h, "Cancha 1"), await SeedCourtAsync(h, "Cancha 2"));
        h.Schedules.SeedEntry(tournamentId, Entry("KO-R2-M1", courtA, Day1, 12, 0));
        h.Schedules.SeedEntry(tournamentId, Entry("KO-R1-M2", courtB, Day1, 9, 0));
        h.Schedules.SeedEntry(tournamentId, Entry("KO-R1-M1", courtA, Day1, 9, 0));
        h.Draws.SeedResult(tournamentId, new MatchResult("KO-R1-M1", MatchStatus.Walkover, [], MatchSide.Home));
        var context = new DefaultHttpContext();

        var result = await PublicTournamentsEndpointsExtensions.GetScheduleAsync(Slug, context, new Sender(h), CancellationToken.None);

        var schedule = Assert.IsType<Ok<PublicTournamentScheduleResponse>>(result).Value!;
        Assert.Equal("public, max-age=15", context.Response.Headers.CacheControl.ToString());
        Assert.Equal(["KO-R1-M1", "KO-R1-M2", "KO-R2-M1"], schedule.Items.Select(item => item.MatchId));
        Assert.Equal(["Cancha 1", "Cancha 2", "Cancha 1"], schedule.Items.Select(item => item.CourtName));
        Assert.Equal(["semifinal", "semifinal", "final"], schedule.Items.Select(item => item.RoundName));
        Assert.Equal(("2026-11-20", "09:00"), (schedule.Items[0].Date, schedule.Items[0].Start));

        var first = Match(stored, "KO-R1-M1");
        var winner = Name(stored, ((ParticipantSlot)first.Home).ParticipantId);
        Assert.Equal([winner, Name(stored, ((ParticipantSlot)first.Away).ParticipantId)], schedule.Items[0].Participants);
        Assert.Equal("walkover", schedule.Items[0].Result!.Status);
        Assert.Null(schedule.Items[1].Result);
        // The final knows its first finalist once the semifinal is decided.
        Assert.Equal([winner], schedule.Items[2].Participants);

        using var json = JsonDocument.Parse(JsonSerializer.Serialize(schedule, Web));
        var item = json.RootElement.GetProperty("items")[0];
        Assert.Equal(["matchId", "roundName", "date", "start", "courtName", "participants", "result"], item.EnumerateObject().Select(p => p.Name));
        Assert.DoesNotContain("courtId", json.RootElement.GetRawText(), StringComparison.Ordinal);
        Assert.DoesNotContain("registrationId", json.RootElement.GetRawText(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task GetSchedule_SkipsEntriesOfUnknownMatchesAndCourts()
    {
        var h = new PublicTournamentsTestHarness();
        var (tournamentId, _) = SeedPublished(h, Knockout(2));
        var court = await SeedCourtAsync(h, "Cancha 1");
        h.Schedules.SeedEntry(tournamentId, Entry("KO-R9-M9", court, Day1, 9, 0));
        h.Schedules.SeedEntry(tournamentId, Entry("KO-R1-M1", Guid.NewGuid(), Day1, 9, 0));

        var schedule = Assert.IsType<Ok<PublicTournamentScheduleResponse>>(await PublicTournamentsEndpointsExtensions.GetScheduleAsync(
            Slug, new DefaultHttpContext(), new Sender(h), CancellationToken.None)).Value!;

        Assert.Empty(schedule.Items);
    }

    [Theory]
    [InlineData("unknown", "public_tournaments.not_found")]
    [InlineData("malformed", "public_tournaments.not_found")]
    [InlineData("draft", "public_draws.not_found")]
    [InlineData("none", "public_draws.not_found")]
    public async Task GetSchedule_WithoutAPublishedDrawOfAShowcaseTournament_IsNotFound(string scenario, string code)
    {
        var h = new PublicTournamentsTestHarness();
        var tournamentId = Guid.NewGuid();
        h.Tournaments.Items.Add(Record(Slug, id: tournamentId));
        if (scenario == "draft")
            h.Draws.SeedDraft(tournamentId, Guid.NewGuid(), Knockout(2));
        var slug = scenario switch { "unknown" => "open-sur-zzz999", "malformed" => "NOT A SLUG", _ => Slug };

        var result = await PublicTournamentsEndpointsExtensions.GetScheduleAsync(slug, new DefaultHttpContext(), new Sender(h), CancellationToken.None);

        var problem = Assert.IsType<ProblemHttpResult>(result);
        Assert.Equal(StatusCodes.Status404NotFound, problem.StatusCode);
        Assert.Equal(code, problem.ProblemDetails.Extensions["code"]);
        if (scenario == "malformed")
            Assert.Empty(h.Tournaments.SlugLookups);
    }

    [Fact]
    public async Task GetDraw_EachMatchCarriesItsSchedule_OrNull()
    {
        var h = new PublicTournamentsTestHarness();
        var (tournamentId, _) = SeedPublished(h, Knockout(4));
        var court = await SeedCourtAsync(h, "Cancha Central");
        h.Schedules.SeedEntry(tournamentId, Entry("KO-R1-M2", court, Day1, 18, 30));

        var draw = Assert.IsType<Ok<TournamentDrawResponse>>(await PublicTournamentsEndpointsExtensions.GetDrawAsync(
            Slug, new DefaultHttpContext(), new Sender(h), CancellationToken.None)).Value!;

        var matches = draw.Phases.SelectMany(phase => phase.Rounds).SelectMany(round => round.Matches).ToList();
        Assert.Equal(new DrawMatchScheduleResponse("2026-11-20", "18:30", "Cancha Central"), matches.Single(m => m.Id == "KO-R1-M2").Schedule);
        Assert.All(matches.Where(m => m.Id != "KO-R1-M2"), m => Assert.Null(m.Schedule));

        using var json = JsonDocument.Parse(JsonSerializer.Serialize(draw, Web));
        var round = json.RootElement.GetProperty("phases")[0].GetProperty("rounds")[0].GetProperty("matches");
        Assert.Equal(JsonValueKind.Null, round[0].GetProperty("schedule").ValueKind);
        Assert.Equal(
            """{"date":"2026-11-20","start":"18:30","courtName":"Cancha Central"}""",
            round[1].GetProperty("schedule").GetRawText());
    }

    private static (Guid TournamentId, TournamentDrawRecord Stored) SeedPublished(PublicTournamentsTestHarness h, TournamentDrawRequestBody body)
    {
        var tournamentId = Guid.NewGuid();
        h.Tournaments.Items.Add(Record(Slug, id: tournamentId));
        var stored = h.Draws.SeedDraft(tournamentId, Guid.NewGuid(), body);
        h.Draws.SeedStatus(tournamentId, TournamentDrawStatus.Published);
        return (tournamentId, stored);
    }

    private static async Task<Guid> SeedCourtAsync(PublicTournamentsTestHarness h, string name)
    {
        var court = Court.Reconstitute(new CourtId(Guid.NewGuid()), new ComplexId(Guid.NewGuid()), name, true, DateTime.UtcNow);
        await h.Courts.AddAsync(court);
        return court.Id.Value;
    }

    private static ScheduledMatch Entry(string matchId, Guid courtId, DateOnly date, int hour, int minute) =>
        new(matchId, courtId, date, new TimeOnly(hour, minute), new TimeOnly(hour, minute).AddMinutes(90));

    private static Match Match(TournamentDrawRecord stored, string id) =>
        stored.Structure.Phases.SelectMany(phase => phase.Matches).Single(match => match.Id == id);

    private static string Name(TournamentDrawRecord stored, string participantId) =>
        stored.Structure.Participants.Single(participant => participant.Id == participantId).DisplayName;

    private sealed class Sender(PublicTournamentsTestHarness h) : ISender
    {
        public async Task<TResponse> Send<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken = default)
        {
            object result = request switch
            {
                GetPublicTournamentScheduleQuery query => await h.Schedule.Handle(query, cancellationToken),
                GetPublicTournamentDrawQuery query => await h.Draw.Handle(query, cancellationToken),
                _ => throw new NotSupportedException(request.GetType().Name),
            };
            return (TResponse)result;
        }

        public Task Send<TRequest>(TRequest request, CancellationToken cancellationToken = default)
            where TRequest : IRequest => throw new NotSupportedException();

        public Task<object?> Send(object request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public IAsyncEnumerable<TResponse> CreateStream<TResponse>(IStreamRequest<TResponse> request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public IAsyncEnumerable<object?> CreateStream(object request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }
}
