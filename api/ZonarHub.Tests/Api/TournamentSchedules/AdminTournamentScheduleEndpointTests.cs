using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using ZonarHub.ApiService.Endpoints.Admin.Circuit.Tournaments;
using ZonarHub.Application.Features.AdminTournaments;
using ZonarHub.Application.Features.TournamentDraws;
using ZonarHub.Application.Features.TournamentSchedules;
using ZonarHub.Domain.Registrations;
using ZonarHub.Domain.Scheduling;
using ZonarHub.Tests.Application.TournamentSchedules;
using static ZonarHub.Tests.Application.TournamentDraws.TournamentDrawBodies;
using Endpoints = ZonarHub.ApiService.Endpoints.Admin.Circuit.Tournaments.AdminTournamentScheduleEndpointsExtensions;

namespace ZonarHub.Tests.Api.TournamentSchedules;

/// <summary>
/// Admin court slots and match schedule of a tournament (S2, S3, S5 of <c>match-scheduling.md</c>) driven through the
/// real handlers: the draw endpoints' tenant rule, slot validation, generation, manual moves with warnings and the JSON
/// contract.
/// </summary>
public sealed class AdminTournamentScheduleEndpointTests
{
    private const string Day1 = "2026-06-01";
    private const string Day2 = "2026-06-02";
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    public static TheoryData<string> Operations => new()
    {
        "getSlots", "replaceSlots", "get", "generate", "update", "delete",
    };

    [Theory]
    [MemberData(nameof(Operations))]
    public async Task EveryEndpoint_AnotherTenantsTournament_IsForbiddenWithoutWriting(string operation)
    {
        var h = new TournamentScheduleTestHarness();
        var tournament = await h.Draw.ForeignTournamentWithDrawAsync();

        var result = await InvokeAsync(operation, h, tournament.Id);

        var problem = Assert.IsType<ProblemHttpResult>(result);
        Assert.Equal(StatusCodes.Status403Forbidden, problem.StatusCode);
        Assert.Equal(AdminTournamentErrors.Forbidden.Code, problem.ProblemDetails.Extensions["code"]);
        Assert.Empty(h.Schedules.Writes);
    }

    [Theory]
    [MemberData(nameof(Operations))]
    public async Task EveryEndpoint_UnknownTournament_IsNotFoundWithoutWriting(string operation)
    {
        var h = new TournamentScheduleTestHarness();
        await h.Draw.OwnTournamentAsync();

        var result = await InvokeAsync(operation, h, Guid.NewGuid());

        AssertProblem(result, StatusCodes.Status404NotFound, AdminTournamentErrors.NotFound.Code);
        Assert.Empty(h.Schedules.Writes);
    }

    [Theory]
    [InlineData("get")]
    [InlineData("generate")]
    [InlineData("update")]
    [InlineData("delete")]
    public async Task ScheduleEndpoints_TournamentWithoutDraw_AreNotFound(string operation)
    {
        var h = new TournamentScheduleTestHarness();
        var (tournament, _, _, _) = await h.TournamentWithCourtsAsync();

        var result = await InvokeAsync(operation, h, tournament.Id);

        AssertProblem(result, StatusCodes.Status404NotFound, "draws.not_found");
        Assert.Empty(h.Schedules.Writes);
    }

    [Fact]
    public async Task ReplaceSlots_ValidSet_IsStored_AndReadBackByDateStartAndCourtName_WithoutADraw()
    {
        var h = new TournamentScheduleTestHarness();
        var (tournament, first, second, _) = await h.TournamentWithCourtsAsync();

        var replaced = Slots(await Endpoints.ReplaceSlotsAsync(
            tournament.Id,
            new TournamentCourtSlotsBody(
            [
                new(first.Id.Value, Day2, "09:00", "13:00"),
                new(second.Id.Value, Day1, "18:00", "22:00"),
                new(first.Id.Value, Day1, "18:00", "22:00"),
                new(first.Id.Value, Day1, "09:00", "12:00"),
            ]),
            h.Sender,
            CancellationToken.None));
        var read = Slots(await Endpoints.GetSlotsAsync(tournament.Id, h.Sender, CancellationToken.None));

        var expected = new[]
        {
            new TournamentCourtSlotResponse(first.Id.Value, Day1, "09:00", "12:00"),
            new TournamentCourtSlotResponse(first.Id.Value, Day1, "18:00", "22:00"),
            new TournamentCourtSlotResponse(second.Id.Value, Day1, "18:00", "22:00"),
            new TournamentCourtSlotResponse(first.Id.Value, Day2, "09:00", "13:00"),
        };
        Assert.Equal(expected, replaced.Items);
        Assert.Equal(expected, read.Items);
        Assert.Equal(["slots"], h.Schedules.Writes);
        Assert.StartsWith(
            $$"""{"items":[{"courtId":"{{first.Id.Value}}","date":"2026-06-01","start":"09:00","end":"12:00"},""",
            JsonSerializer.Serialize(read, Web),
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task ReplaceSlots_EmptyList_ClearsTheSlots()
    {
        var h = new TournamentScheduleTestHarness();
        var (tournament, first, _, _) = await h.TournamentWithCourtsAsync();
        h.Schedules.SeedSlots(tournament.Id, new CourtSlot(first.Id.Value, new DateOnly(2026, 6, 1), new TimeOnly(9, 0), new TimeOnly(10, 0)));

        var replaced = Slots(await Endpoints.ReplaceSlotsAsync(
            tournament.Id, new TournamentCourtSlotsBody([]), h.Sender, CancellationToken.None));

        Assert.Empty(replaced.Items);
        Assert.Empty(Slots(await Endpoints.GetSlotsAsync(tournament.Id, h.Sender, CancellationToken.None)).Items);
    }

    public static TheoryData<string> InvalidSlots => new()
    {
        "items", "null", "court", "missingCourt", "foreignCourt", "before", "after", "date", "time", "reversed", "overlap",
    };

    [Theory]
    [MemberData(nameof(InvalidSlots))]
    public async Task ReplaceSlots_InvalidSet_IsBadRequestWithoutWriting(string kind)
    {
        var h = new TournamentScheduleTestHarness();
        var (tournament, first, _, foreign) = await h.TournamentWithCourtsAsync();
        var court = first.Id.Value;
        IReadOnlyList<TournamentCourtSlotBody?>? items = kind switch
        {
            "items" => null,
            "null" => [null],
            "court" => [new(Guid.NewGuid(), Day1, "09:00", "10:00")],
            "missingCourt" => [new(null, Day1, "09:00", "10:00")],
            "foreignCourt" => [new(foreign.Id.Value, Day1, "09:00", "10:00")],
            "before" => [new(court, "2026-05-31", "09:00", "10:00")],
            "after" => [new(court, "2026-06-03", "09:00", "10:00")],
            "date" => [new(court, "01/06/2026", "09:00", "10:00")],
            "time" => [new(court, Day1, "9:00", "10:00")],
            "reversed" => [new(court, Day1, "10:00", "09:00")],
            _ => [new(court, Day1, "09:00", "11:00"), new(court, Day1, "10:00", "12:00")],
        };

        var result = await Endpoints.ReplaceSlotsAsync(tournament.Id, new TournamentCourtSlotsBody(items), h.Sender, CancellationToken.None);

        AssertProblem(result, StatusCodes.Status400BadRequest, "schedule.invalid_slots");
        Assert.Empty(h.Schedules.Writes);
    }

    [Fact]
    public async Task GetSlots_HidesStoredSlotsOfCourtsTheTournamentNoLongerUses()
    {
        var h = new TournamentScheduleTestHarness();
        var (tournament, first, second, _) = await h.TournamentWithCourtsAsync();
        h.Schedules.SeedSlots(
            tournament.Id,
            new CourtSlot(first.Id.Value, new DateOnly(2026, 6, 1), new TimeOnly(9, 0), new TimeOnly(10, 0)),
            new CourtSlot(second.Id.Value, new DateOnly(2026, 6, 1), new TimeOnly(9, 0), new TimeOnly(10, 0)));
        await h.Draw.AtComplexAsync(tournament, await h.Draw.Complexes.GetByIdAsync(new(tournament.ComplexId!.Value)), second);

        var read = Slots(await Endpoints.GetSlotsAsync(tournament.Id, h.Sender, CancellationToken.None));

        Assert.Equal([second.Id.Value], read.Items.Select(slot => slot.CourtId));
    }

    [Fact]
    public async Task Generate_Knockout_PlacesTheSemifinalsOnBothCourts_AndTheFinalAfterThem_AndStoresIt()
    {
        var h = new TournamentScheduleTestHarness();
        var (tournament, first, second, _) = await h.TournamentWithCourtsAsync();
        h.Draw.Draws.SeedDraft(tournament, Knockout(4));
        await ReplaceSlotsAsync(h, tournament.Id, new TournamentCourtSlotBody(first.Id.Value, Day1, "09:00", "13:00"), new TournamentCourtSlotBody(second.Id.Value, Day1, "09:00", "13:00"));

        var generated = Schedule(await Endpoints.GenerateAsync(tournament.Id, null, h.Sender, CancellationToken.None));
        var read = Schedule(await Endpoints.GetAsync(tournament.Id, h.Sender, CancellationToken.None));

        var expected = new[]
        {
            new TournamentScheduleEntryResponse("KO-R1-M1", first.Id.Value, Day1, "09:00", "10:30", false),
            new TournamentScheduleEntryResponse("KO-R1-M2", second.Id.Value, Day1, "09:00", "10:30", false),
            new TournamentScheduleEntryResponse("KO-R2-M1", first.Id.Value, Day1, "10:30", "12:00", false),
        };
        Assert.Equal(expected, generated.Items);
        Assert.Empty(generated.Unplaced);
        Assert.Equal(expected, read.Items);
        Assert.Empty(read.Unplaced);
        Assert.Equal(["slots", "entries"], h.Schedules.Writes);

        using var json = JsonDocument.Parse(JsonSerializer.Serialize(read, Web));
        Assert.Equal(["items", "unplaced"], json.RootElement.EnumerateObject().Select(p => p.Name));
        Assert.Equal(
            ["matchId", "courtId", "date", "start", "end", "locked"],
            json.RootElement.GetProperty("items")[0].EnumerateObject().Select(p => p.Name));
    }

    [Fact]
    public async Task Generate_TightSlots_ReportsTheUnplacedMatchesWithTheirReasons()
    {
        var h = new TournamentScheduleTestHarness();
        var (tournament, first, _, _) = await h.TournamentWithCourtsAsync(matchDurationMinutes: 60);
        h.Draw.Draws.SeedDraft(tournament, Knockout(4));
        await ReplaceSlotsAsync(h, tournament.Id, new TournamentCourtSlotBody(first.Id.Value, Day1, "09:00", "10:30"));

        var generated = Schedule(await Endpoints.GenerateAsync(tournament.Id, new GenerateTournamentScheduleBody(), h.Sender, CancellationToken.None));
        var read = Schedule(await Endpoints.GetAsync(tournament.Id, h.Sender, CancellationToken.None));

        Assert.Equal([new TournamentScheduleEntryResponse("KO-R1-M1", first.Id.Value, Day1, "09:00", "10:00", false)], generated.Items);
        var unplaced = new[]
        {
            new TournamentUnplacedMatchResponse("KO-R1-M2", "no_slot"),
            new TournamentUnplacedMatchResponse("KO-R2-M1", "waiting_for_previous_round"),
        };
        Assert.Equal(unplaced, generated.Unplaced);
        Assert.Equal(unplaced, read.Unplaced);
        Assert.Equal(
            """{"matchId":"KO-R1-M2","reason":"no_slot"}""",
            JsonSerializer.Serialize(generated.Unplaced[0], Web));
    }

    [Fact]
    public async Task Generate_ParticipantImportedFromARegistration_IsPlacedInsideItsAvailability()
    {
        var h = new TournamentScheduleTestHarness();
        var (tournament, first, _, _) = await h.TournamentWithCourtsAsync();
        var registrationId = await h.RegistrationWithAvailabilityAsync(
            tournament,
            RegistrationAvailability.Reconstitute(
                AvailabilityKind.Available, [new AvailabilityWindow(new DateOnly(2026, 6, 1), new TimeOnly(11, 0), new TimeOnly(13, 0))]));
        var body = Knockout(4);
        var stored = h.Draw.Draws.SeedDraft(
            tournament, body with { Participants = [body.Participants![0]! with { RegistrationId = registrationId }, .. body.Participants.Skip(1)] });
        await ReplaceSlotsAsync(h, tournament.Id, new TournamentCourtSlotBody(first.Id.Value, Day1, "09:00", "13:00"), new TournamentCourtSlotBody(first.Id.Value, Day2, "09:00", "13:00"));

        var generated = Schedule(await Endpoints.GenerateAsync(tournament.Id, null, h.Sender, CancellationToken.None));

        var semifinals = stored.Structure.Phases.Single().Rounds[0].Matches;
        var withP1 = semifinals.Single(m => m.Home is ZonarHub.Domain.Draws.ParticipantSlot { ParticipantId: "p1" }
            || m.Away is ZonarHub.Domain.Draws.ParticipantSlot { ParticipantId: "p1" }).Id;
        var other = semifinals.Single(m => m.Id != withP1).Id;
        Assert.Equal(
            [
                new TournamentScheduleEntryResponse(other, first.Id.Value, Day1, "09:00", "10:30", false),
                new TournamentScheduleEntryResponse(withP1, first.Id.Value, Day1, "11:00", "12:30", false),
                new TournamentScheduleEntryResponse("KO-R2-M1", first.Id.Value, Day2, "09:00", "10:30", false),
            ],
            generated.Items);
    }

    [Fact]
    public async Task Generate_DraftWithoutRegistrationIds_SchedulesWithoutAvailability()
    {
        var h = new TournamentScheduleTestHarness();
        var (tournament, first, _, _) = await h.TournamentWithCourtsAsync();
        await h.RegistrationWithAvailabilityAsync(
            tournament,
            RegistrationAvailability.Reconstitute(
                AvailabilityKind.Unavailable, [new AvailabilityWindow(new DateOnly(2026, 6, 1), new TimeOnly(0, 0), new TimeOnly(23, 0))]));
        h.Draw.Draws.SeedDraft(tournament, Knockout(2));
        await ReplaceSlotsAsync(h, tournament.Id, new TournamentCourtSlotBody(first.Id.Value, Day1, "09:00", "13:00"));

        var generated = Schedule(await Endpoints.GenerateAsync(tournament.Id, null, h.Sender, CancellationToken.None));

        Assert.Equal([new TournamentScheduleEntryResponse("KO-R1-M1", first.Id.Value, Day1, "09:00", "10:30", false)], generated.Items);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Generate_KeepLocked_KeepsLockedEntries_OtherwiseReplacesEveryEntry(bool keepLocked)
    {
        var h = new TournamentScheduleTestHarness();
        var (tournament, first, second, _) = await h.TournamentWithCourtsAsync();
        h.Draw.Draws.SeedDraft(tournament, Knockout(4));
        await ReplaceSlotsAsync(h, tournament.Id, new TournamentCourtSlotBody(first.Id.Value, Day1, "09:00", "13:00"), new TournamentCourtSlotBody(second.Id.Value, Day1, "09:00", "13:00"));
        h.Schedules.SeedEntry(tournament.Id, new ScheduledMatch(
            "KO-R1-M2", second.Id.Value, new DateOnly(2026, 6, 1), new TimeOnly(11, 0), new TimeOnly(12, 30), Locked: true));
        h.Schedules.SeedEntry(tournament.Id, new ScheduledMatch(
            "KO-R1-M1", second.Id.Value, new DateOnly(2026, 6, 2), new TimeOnly(18, 0), new TimeOnly(19, 30)));

        var generated = Schedule(await Endpoints.GenerateAsync(
            tournament.Id, new GenerateTournamentScheduleBody(keepLocked), h.Sender, CancellationToken.None));

        Assert.Equal(
            keepLocked
                ?
                [
                    new TournamentScheduleEntryResponse("KO-R1-M1", first.Id.Value, Day1, "09:00", "10:30", false),
                    new TournamentScheduleEntryResponse("KO-R1-M2", second.Id.Value, Day1, "11:00", "12:30", true),
                ]
                :
                [
                    new TournamentScheduleEntryResponse("KO-R1-M1", first.Id.Value, Day1, "09:00", "10:30", false),
                    new TournamentScheduleEntryResponse("KO-R1-M2", second.Id.Value, Day1, "09:00", "10:30", false),
                    new TournamentScheduleEntryResponse("KO-R2-M1", first.Id.Value, Day1, "10:30", "12:00", false),
                ],
            generated.Items);
        Assert.Equal(
            keepLocked ? [new TournamentUnplacedMatchResponse("KO-R2-M1", "no_slot")] : [],
            generated.Unplaced);
    }

    [Fact]
    public async Task Get_IgnoresStoredEntriesOfMatchesTheDrawNoLongerHas()
    {
        var h = new TournamentScheduleTestHarness();
        var (tournament, first, _, _) = await h.TournamentWithCourtsAsync();
        h.Draw.Draws.SeedDraft(tournament, Knockout(2));
        h.Schedules.SeedEntry(tournament.Id, new ScheduledMatch(
            "KO-R2-M1", first.Id.Value, new DateOnly(2026, 6, 1), new TimeOnly(9, 0), new TimeOnly(10, 30)));

        var read = Schedule(await Endpoints.GetAsync(tournament.Id, h.Sender, CancellationToken.None));

        Assert.Empty(read.Items);
        Assert.Equal([new TournamentUnplacedMatchResponse("KO-R1-M1", "no_slot")], read.Unplaced);
    }

    [Fact]
    public async Task UpdateEntry_FreeMove_IsStoredWithoutWarnings_AndEndsOneDurationLater()
    {
        var h = new TournamentScheduleTestHarness();
        var (tournament, first, _, _) = await h.TournamentWithCourtsAsync(matchDurationMinutes: 75);
        h.Draw.Draws.SeedDraft(tournament, Knockout(4));
        await ReplaceSlotsAsync(h, tournament.Id, new TournamentCourtSlotBody(first.Id.Value, Day1, "09:00", "13:00"));

        var updated = Entry(await Endpoints.UpdateEntryAsync(
            tournament.Id, "KO-R1-M2", new TournamentScheduleEntryBody(first.Id.Value, Day1, "10:00", Locked: true), h.Sender, CancellationToken.None));

        Assert.Equal(
            new TournamentScheduleEntryUpdateResponse("KO-R1-M2", first.Id.Value, Day1, "10:00", "11:15", true, []),
            updated with { Warnings = [] });
        Assert.Empty(updated.Warnings);
        Assert.Equal(["slots", "entry:KO-R1-M2"], h.Schedules.Writes);
        Assert.Equal(
            [new TournamentScheduleEntryResponse("KO-R1-M2", first.Id.Value, Day1, "10:00", "11:15", true)],
            Schedule(await Endpoints.GetAsync(tournament.Id, h.Sender, CancellationToken.None)).Items);
        Assert.Equal(
            $$"""{"matchId":"KO-R1-M2","courtId":"{{first.Id.Value}}","date":"2026-06-01","start":"10:00","end":"11:15","locked":true,"warnings":[]}""",
            JsonSerializer.Serialize(updated, Web));
    }

    [Fact]
    public async Task UpdateEntry_ConflictingMove_IsStoredAnyway_WithItsWarnings()
    {
        var h = new TournamentScheduleTestHarness();
        var (tournament, first, second, _) = await h.TournamentWithCourtsAsync();
        h.Draw.Draws.SeedDraft(tournament, Knockout(4));
        await ReplaceSlotsAsync(h, tournament.Id, new TournamentCourtSlotBody(first.Id.Value, Day1, "09:00", "13:00"));
        await Endpoints.GenerateAsync(tournament.Id, null, h.Sender, CancellationToken.None);

        var final = Entry(await Endpoints.UpdateEntryAsync(
            tournament.Id, "KO-R2-M1", new TournamentScheduleEntryBody(first.Id.Value, Day1, "09:30"), h.Sender, CancellationToken.None));
        var offSlot = Entry(await Endpoints.UpdateEntryAsync(
            tournament.Id, "KO-R1-M2", new TournamentScheduleEntryBody(second.Id.Value, Day2, "20:00"), h.Sender, CancellationToken.None));

        Assert.Equal(["court_busy", "before_previous_round"], final.Warnings);
        Assert.Equal(["outside_slot"], offSlot.Warnings);
        var stored = Schedule(await Endpoints.GetAsync(tournament.Id, h.Sender, CancellationToken.None)).Items;
        Assert.Contains(new TournamentScheduleEntryResponse("KO-R2-M1", first.Id.Value, Day1, "09:30", "11:00", false), stored);
        Assert.Contains(new TournamentScheduleEntryResponse("KO-R1-M2", second.Id.Value, Day2, "20:00", "21:30", false), stored);
    }

    [Fact]
    public async Task UpdateEntry_ParticipantWarnings_ComeFromTheRegistrationAndTheOtherEntries()
    {
        var h = new TournamentScheduleTestHarness();
        var (tournament, first, second, _) = await h.TournamentWithCourtsAsync();
        var registrationId = await h.RegistrationWithAvailabilityAsync(
            tournament,
            RegistrationAvailability.Reconstitute(
                AvailabilityKind.Unavailable, [new AvailabilityWindow(new DateOnly(2026, 6, 1), new TimeOnly(9, 0), new TimeOnly(10, 0))]));
        var body = RoundRobin(3);
        var stored = h.Draw.Draws.SeedDraft(
            tournament, body with { Participants = body.Participants!.Select(p => p! with { RegistrationId = registrationId }).ToList() });
        var matches = stored.Structure.Phases.Single().Matches.ToList();
        await ReplaceSlotsAsync(h, tournament.Id, new TournamentCourtSlotBody(first.Id.Value, Day1, "09:00", "13:00"), new TournamentCourtSlotBody(second.Id.Value, Day1, "09:00", "13:00"));
        h.Schedules.SeedEntry(tournament.Id, new ScheduledMatch(
            matches[0].Id, first.Id.Value, new DateOnly(2026, 6, 1), new TimeOnly(9, 0), new TimeOnly(10, 30)));

        var moved = Entry(await Endpoints.UpdateEntryAsync(
            tournament.Id, matches[1].Id, new TournamentScheduleEntryBody(second.Id.Value, Day1, "09:00"), h.Sender, CancellationToken.None));

        Assert.Equal(["participant_unavailable", "participant_busy", "before_previous_round"], moved.Warnings);
    }

    public static TheoryData<string> InvalidEntries => new()
    {
        "body", "court", "foreignCourt", "date", "before", "after", "time", "midnight",
    };

    [Theory]
    [MemberData(nameof(InvalidEntries))]
    public async Task UpdateEntry_InvalidEntry_IsBadRequestWithoutWriting(string kind)
    {
        var h = new TournamentScheduleTestHarness();
        var (tournament, first, _, foreign) = await h.TournamentWithCourtsAsync();
        h.Draw.Draws.SeedDraft(tournament, Knockout(2));
        var court = first.Id.Value;
        var body = kind switch
        {
            "body" => null!,
            "court" => new TournamentScheduleEntryBody(null, Day1, "09:00"),
            "foreignCourt" => new TournamentScheduleEntryBody(foreign.Id.Value, Day1, "09:00"),
            "date" => new TournamentScheduleEntryBody(court, "2026-6-1", "09:00"),
            "before" => new TournamentScheduleEntryBody(court, "2026-05-31", "09:00"),
            "after" => new TournamentScheduleEntryBody(court, "2026-06-03", "09:00"),
            "time" => new TournamentScheduleEntryBody(court, Day1, "25:00"),
            _ => new TournamentScheduleEntryBody(court, Day1, "22:30"),
        };

        var result = await Endpoints.UpdateEntryAsync(tournament.Id, "KO-R1-M1", body, h.Sender, CancellationToken.None);

        AssertProblem(result, StatusCodes.Status400BadRequest, "schedule.invalid_entry");
        Assert.Empty(h.Schedules.Writes);
    }

    [Fact]
    public async Task UpdateEntry_LatestStartBeforeMidnight_IsAccepted()
    {
        var h = new TournamentScheduleTestHarness();
        var (tournament, first, _, _) = await h.TournamentWithCourtsAsync();
        h.Draw.Draws.SeedDraft(tournament, Knockout(2));

        var updated = Entry(await Endpoints.UpdateEntryAsync(
            tournament.Id, "KO-R1-M1", new TournamentScheduleEntryBody(first.Id.Value, Day1, "22:29"), h.Sender, CancellationToken.None));

        Assert.Equal(("22:29", "23:59"), (updated.Start, updated.End));
    }

    [Theory]
    [InlineData("update", "KO-R9-M9")]
    [InlineData("update", "bye")]
    [InlineData("delete", "KO-R9-M9")]
    [InlineData("delete", "bye")]
    public async Task EntryEndpoints_UnknownMatchOrBye_AreNotFoundWithoutWriting(string operation, string matchId)
    {
        var h = new TournamentScheduleTestHarness();
        var (tournament, first, _, _) = await h.TournamentWithCourtsAsync();
        var stored = h.Draw.Draws.SeedDraft(tournament, Knockout(3));
        var id = matchId == "bye" ? stored.Structure.Phases.Single().Matches.Single(m => m.IsBye).Id : matchId;

        var result = operation == "update"
            ? await Endpoints.UpdateEntryAsync(tournament.Id, id, new TournamentScheduleEntryBody(first.Id.Value, Day1, "09:00"), h.Sender, CancellationToken.None)
            : await Endpoints.DeleteEntryAsync(tournament.Id, id, h.Sender, CancellationToken.None);

        AssertProblem(result, StatusCodes.Status404NotFound, "schedule.unknown_match");
        Assert.Empty(h.Schedules.Writes);
    }

    [Fact]
    public async Task DeleteEntry_UnschedulesTheMatch_AndIsIdempotent()
    {
        var h = new TournamentScheduleTestHarness();
        var (tournament, first, _, _) = await h.TournamentWithCourtsAsync();
        h.Draw.Draws.SeedDraft(tournament, Knockout(2));
        h.Schedules.SeedEntry(tournament.Id, new ScheduledMatch(
            "KO-R1-M1", first.Id.Value, new DateOnly(2026, 6, 1), new TimeOnly(9, 0), new TimeOnly(10, 30)));

        var deleted = await Endpoints.DeleteEntryAsync(tournament.Id, "KO-R1-M1", h.Sender, CancellationToken.None);
        var again = await Endpoints.DeleteEntryAsync(tournament.Id, "KO-R1-M1", h.Sender, CancellationToken.None);

        Assert.IsType<NoContent>(deleted);
        Assert.IsType<NoContent>(again);
        Assert.Empty(Schedule(await Endpoints.GetAsync(tournament.Id, h.Sender, CancellationToken.None)).Items);
        Assert.Equal(["delete:KO-R1-M1", "delete:KO-R1-M1"], h.Schedules.Writes);
    }

    [Fact]
    public void ScheduleEndpoints_AreMappedUnderTheTournamentAndRequireTheAdminPolicy()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Services.AddSingleton(new TournamentScheduleTestHarness().Sender);
        var app = builder.Build();
        app.MapAdminTournamentScheduleEndpoints();

        var endpoints = ((IEndpointRouteBuilder)app).DataSources
            .SelectMany(source => source.Endpoints)
            .OfType<RouteEndpoint>()
            .ToList();

        const string Prefix = "/api/admin/tournaments/{tournamentId:guid}/schedule";
        Assert.Equal(
            [
                $"DELETE {Prefix}/matches/{{matchId}}",
                $"GET {Prefix}/",
                $"GET {Prefix}/slots",
                $"POST {Prefix}/generate",
                $"PUT {Prefix}/matches/{{matchId}}",
                $"PUT {Prefix}/slots",
            ],
            endpoints
                .Select(e => $"{e.Metadata.GetMetadata<HttpMethodMetadata>()!.HttpMethods.Single()} {e.RoutePattern.RawText}")
                .Order(StringComparer.Ordinal));
        foreach (var endpoint in endpoints)
        {
            Assert.Null(endpoint.Metadata.GetMetadata<IAllowAnonymous>());
            Assert.Contains(endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>(), a => a.Policy == "AdminOrAbove");
            Assert.False(string.IsNullOrWhiteSpace(endpoint.Metadata.GetMetadata<IEndpointSummaryMetadata>()?.Summary));
            Assert.False(string.IsNullOrWhiteSpace(endpoint.Metadata.GetMetadata<IEndpointDescriptionMetadata>()?.Description));
            Assert.Contains(endpoint.Metadata.GetOrderedMetadata<IProducesResponseTypeMetadata>(), p => p.StatusCode == StatusCodes.Status403Forbidden);
            Assert.Contains(endpoint.Metadata.GetOrderedMetadata<IProducesResponseTypeMetadata>(), p => p.StatusCode == StatusCodes.Status404NotFound);
        }
    }

    private static Task<IResult> InvokeAsync(string operation, TournamentScheduleTestHarness h, Guid tournamentId) => operation switch
    {
        "getSlots" => Endpoints.GetSlotsAsync(tournamentId, h.Sender, CancellationToken.None),
        "replaceSlots" => Endpoints.ReplaceSlotsAsync(tournamentId, new TournamentCourtSlotsBody([]), h.Sender, CancellationToken.None),
        "get" => Endpoints.GetAsync(tournamentId, h.Sender, CancellationToken.None),
        "generate" => Endpoints.GenerateAsync(tournamentId, null, h.Sender, CancellationToken.None),
        "update" => Endpoints.UpdateEntryAsync(tournamentId, "KO-R1-M1", new TournamentScheduleEntryBody(Guid.NewGuid(), Day1, "09:00"), h.Sender, CancellationToken.None),
        _ => Endpoints.DeleteEntryAsync(tournamentId, "KO-R1-M1", h.Sender, CancellationToken.None),
    };

    private static async Task ReplaceSlotsAsync(TournamentScheduleTestHarness h, Guid tournamentId, params TournamentCourtSlotBody[] slots) =>
        Slots(await Endpoints.ReplaceSlotsAsync(tournamentId, new TournamentCourtSlotsBody(slots), h.Sender, CancellationToken.None));

    private static TournamentCourtSlotsResponse Slots(IResult result) => Assert.IsType<Ok<TournamentCourtSlotsResponse>>(result).Value!;

    private static TournamentScheduleResponse Schedule(IResult result) => Assert.IsType<Ok<TournamentScheduleResponse>>(result).Value!;

    private static TournamentScheduleEntryUpdateResponse Entry(IResult result) =>
        Assert.IsType<Ok<TournamentScheduleEntryUpdateResponse>>(result).Value!;

    private static void AssertProblem(IResult result, int status, string code)
    {
        var problem = Assert.IsType<ProblemHttpResult>(result);
        Assert.Equal(status, problem.StatusCode);
        Assert.Equal(code, problem.ProblemDetails.Extensions["code"]);
    }
}
