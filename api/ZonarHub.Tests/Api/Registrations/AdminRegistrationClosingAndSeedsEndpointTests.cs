using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using ZonarHub.ApiService.Endpoints.Admin.Circuit.Tournaments;
using ZonarHub.Application.Abstractions;
using ZonarHub.Application.Features.AdminTournaments;
using ZonarHub.Application.Features.TournamentDraws;
using ZonarHub.Application.Features.TournamentRegistrations;
using ZonarHub.Domain.Registrations;
using ZonarHub.Tests.Application.Registrations;
using static ZonarHub.Tests.Api.Registrations.AdminPlayersEndpointTests;
using Endpoints = ZonarHub.ApiService.Endpoints.Admin.Circuit.Tournaments.AdminTournamentRegistrationsEndpointsExtensions;

namespace ZonarHub.Tests.Api.Registrations;

/// <summary>
/// The organizer's manual close of a tournament's registrations and the seed ranks of its confirmed registrations (S1 of
/// <c>public-registrations.md</c>) through the endpoints and the real handlers. The tenant rule (403, 404) of these
/// endpoints is covered with every registration endpoint in <see cref="AdminTournamentRegistrationsEndpointTests"/>.
/// </summary>
public class AdminRegistrationClosingAndSeedsEndpointTests
{
    // ---------- Close and reopen ----------

    [Fact]
    public async Task Close_IsNoContent_AndTheTournamentReadsClosedAtTheCloseTime()
    {
        var h = new RegistrationsTestHarness();
        var tournament = await h.TournamentAsync(await h.OwnOrganizationAsync());
        var closedAt = RegistrationsTestHarness.Now.AddHours(2);
        h.Tournaments.Users.Clock.UtcNow = closedAt;

        var result = await Endpoints.CloseAsync(tournament.Id, h.Sender, CancellationToken.None);

        Assert.IsType<NoContent>(result);
        var read = await ReadTournamentAsync(h, tournament.Id);
        Assert.Equal((true, (DateTime?)closedAt), (read.RegistrationsClosed, read.RegistrationsClosedAtUtc));
        Assert.Equal([$"close:{tournament.Id}"], h.Tournaments.Tournaments.RegistrationClosings);
    }

    [Fact]
    public async Task Close_Twice_IsNoContentBothTimes_AndKeepsTheFirstCloseTime()
    {
        var h = new RegistrationsTestHarness();
        var tournament = await h.TournamentAsync(await h.OwnOrganizationAsync());
        var first = RegistrationsTestHarness.Now.AddHours(1);
        h.Tournaments.Users.Clock.UtcNow = first;
        await Endpoints.CloseAsync(tournament.Id, h.Sender, CancellationToken.None);
        h.Tournaments.Users.Clock.UtcNow = first.AddHours(1);

        var again = await Endpoints.CloseAsync(tournament.Id, h.Sender, CancellationToken.None);

        Assert.IsType<NoContent>(again);
        Assert.Equal(first, (await ReadTournamentAsync(h, tournament.Id)).RegistrationsClosedAtUtc);
        Assert.Single(h.Tournaments.Tournaments.RegistrationClosings);
    }

    [Fact]
    public async Task Reopen_ClearsTheClose_AndIsIdempotent()
    {
        var h = new RegistrationsTestHarness();
        var tournament = await h.TournamentAsync(await h.OwnOrganizationAsync());
        await Endpoints.CloseAsync(tournament.Id, h.Sender, CancellationToken.None);

        var reopened = await Endpoints.ReopenAsync(tournament.Id, h.Sender, CancellationToken.None);
        var again = await Endpoints.ReopenAsync(tournament.Id, h.Sender, CancellationToken.None);

        Assert.IsType<NoContent>(reopened);
        Assert.IsType<NoContent>(again);
        var read = await ReadTournamentAsync(h, tournament.Id);
        Assert.Equal((false, (DateTime?)null), (read.RegistrationsClosed, read.RegistrationsClosedAtUtc));
        Assert.Equal([$"close:{tournament.Id}", $"reopen:{tournament.Id}"], h.Tournaments.Tournaments.RegistrationClosings);
    }

    [Fact]
    public async Task Reopen_ATournamentThatWasNeverClosed_WritesNothing()
    {
        var h = new RegistrationsTestHarness();
        var tournament = await h.TournamentAsync(await h.OwnOrganizationAsync());

        Assert.IsType<NoContent>(await Endpoints.ReopenAsync(tournament.Id, h.Sender, CancellationToken.None));

        Assert.Empty(h.Tournaments.Tournaments.RegistrationClosings);
        Assert.False((await ReadTournamentAsync(h, tournament.Id)).RegistrationsClosed);
    }

    [Fact]
    public async Task TournamentUpdate_KeepsTheManualClose()
    {
        var h = new RegistrationsTestHarness();
        var tournament = await h.TournamentAsync(await h.OwnOrganizationAsync());
        await Endpoints.CloseAsync(tournament.Id, h.Sender, CancellationToken.None);
        var closed = await ReadTournamentAsync(h, tournament.Id);

        var updated = await h.Sender.Send(new ZonarHub.Application.Features.AdminTournaments.Update.UpdateTournamentCommand(
            tournament.Id, "Renamed", null, null, tournament.SportId, null, null, tournament.ModalityId, null, null, null,
            tournament.StartDate, tournament.EndDate, null, null, null, null, null, null, null, null, null, null, null, null, true, []));

        Assert.True(updated.IsSuccess);
        Assert.Equal(("Renamed", true, closed.RegistrationsClosedAtUtc),
            (updated.Value.Name, updated.Value.RegistrationsClosed, updated.Value.RegistrationsClosedAtUtc));
    }

    // ---------- Seeds ----------

    [Fact]
    public async Task Seeds_SetTheListedConfirmedRegistrations_AndOnlyTheyMoveToTheNextRevision()
    {
        var h = new RegistrationsTestHarness();
        var tournament = await h.TournamentAsync(await h.OwnOrganizationAsync());
        var a = h.SeedRegistration(tournament, RegistrationStatus.Confirmed);
        var b = h.SeedRegistration(tournament, RegistrationStatus.Confirmed);
        var c = h.SeedRegistration(tournament, RegistrationStatus.Confirmed);

        var result = await SeedsAsync(h, tournament, (a, 2), (b, 1));

        Assert.IsType<NoContent>(result);
        var items = await ListAsync(h, tournament);
        Assert.Equal(
            [(a.Registration.Id.Value, (int?)2, 1), (b.Registration.Id.Value, 1, 1), (c.Registration.Id.Value, null, 0)],
            items.Select(r => (r.Id, r.SeedRank, r.Revision)));
        Assert.Equal(["seeds"], h.Registrations.Writes);
    }

    [Fact]
    public async Task Seeds_NullClearsASeed_AndUnlistedRegistrationsKeepTheirs()
    {
        var h = new RegistrationsTestHarness();
        var tournament = await h.TournamentAsync(await h.OwnOrganizationAsync());
        var a = h.SeedRegistration(tournament, RegistrationStatus.Confirmed, 1);
        var b = h.SeedRegistration(tournament, RegistrationStatus.Confirmed, 2);
        var c = h.SeedRegistration(tournament, RegistrationStatus.Confirmed, 3);

        Assert.IsType<NoContent>(await SeedsAsync(h, tournament, (a, null), (b, 1)));

        var items = await ListAsync(h, tournament);
        Assert.Equal(
            [(a.Registration.Id.Value, (int?)null), (b.Registration.Id.Value, 1), (c.Registration.Id.Value, 3)],
            items.Select(r => (r.Id, r.SeedRank)));
        Assert.Equal(
            [(a.Registration.Id.Value, 1), (b.Registration.Id.Value, 1), (c.Registration.Id.Value, 0)],
            items.Select(r => (r.Id, r.Revision)));
    }

    [Fact]
    public async Task Seeds_SwappingTwoRanksInOneRequest_IsAccepted()
    {
        var h = new RegistrationsTestHarness();
        var tournament = await h.TournamentAsync(await h.OwnOrganizationAsync());
        var a = h.SeedRegistration(tournament, RegistrationStatus.Confirmed, 1);
        var b = h.SeedRegistration(tournament, RegistrationStatus.Confirmed, 2);

        Assert.IsType<NoContent>(await SeedsAsync(h, tournament, (a, 2), (b, 1)));

        Assert.Equal([(int?)2, 1], (await ListAsync(h, tournament)).Select(r => r.SeedRank));
    }

    [Fact]
    public async Task Seeds_EmptyOrUnchanged_IsNoContentWithoutWriting()
    {
        var h = new RegistrationsTestHarness();
        var tournament = await h.TournamentAsync(await h.OwnOrganizationAsync());
        var a = h.SeedRegistration(tournament, RegistrationStatus.Confirmed, 1);

        Assert.IsType<NoContent>(await Endpoints.SetSeedsAsync(tournament.Id, new RegistrationSeedsBody(null), h.Sender, CancellationToken.None));
        Assert.IsType<NoContent>(await Endpoints.SetSeedsAsync(tournament.Id, new RegistrationSeedsBody([]), h.Sender, CancellationToken.None));
        Assert.IsType<NoContent>(await SeedsAsync(h, tournament, (a, 1)));

        Assert.Empty(h.Registrations.Writes);
        Assert.Equal((1, 0), (h.Registrations.Find(a.Registration.Id.Value)!.SeedRank, h.Registrations.Find(a.Registration.Id.Value)!.Revision));
    }

    [Theory]
    [InlineData("unknownRegistration", "registrations.not_found_in_tournament")]
    [InlineData("otherTournament", "registrations.not_found_in_tournament")]
    [InlineData("pending", "registrations.seed_not_confirmed")]
    [InlineData("waitlisted", "registrations.seed_not_confirmed")]
    [InlineData("cancelled", "registrations.seed_not_confirmed")]
    [InlineData("pendingCleared", "registrations.seed_not_confirmed")]
    [InlineData("zero", "registrations.seed_out_of_range")]
    [InlineData("negative", "registrations.seed_out_of_range")]
    [InlineData("aboveConfirmedCount", "registrations.seed_out_of_range")]
    [InlineData("sameRankTwice", "registrations.seed_duplicate")]
    [InlineData("rankOfAnUnlistedRegistration", "registrations.seed_duplicate")]
    [InlineData("registrationListedTwice", "registrations.seed_duplicate")]
    public async Task Seeds_Refused_IsBadRequestWithoutWritingAnySeed(string scenario, string code)
    {
        var h = new RegistrationsTestHarness();
        var org = await h.OwnOrganizationAsync();
        var tournament = await h.TournamentAsync(org);
        var a = h.SeedRegistration(tournament, RegistrationStatus.Confirmed, 1);
        var b = h.SeedRegistration(tournament, RegistrationStatus.Confirmed);
        h.SeedRegistration(tournament, RegistrationStatus.Confirmed);
        var pending = h.SeedRegistration(tournament, RegistrationStatus.Pending);
        var waitlisted = h.SeedRegistration(tournament, RegistrationStatus.Waitlisted);
        var cancelled = h.SeedRegistration(tournament, RegistrationStatus.Cancelled);
        var other = await h.TournamentAsync(org);
        var elsewhere = h.SeedRegistration(other, RegistrationStatus.Confirmed);
        var before = await SnapshotAsync(h, tournament.Id, other.Id);
        (Guid Id, int? Rank)[] seeds = scenario switch
        {
            "unknownRegistration" => [(b.Registration.Id.Value, 2), (Guid.NewGuid(), 3)],
            "otherTournament" => [(elsewhere.Registration.Id.Value, 2)],
            "pending" => [(b.Registration.Id.Value, 2), (pending.Registration.Id.Value, 3)],
            "waitlisted" => [(waitlisted.Registration.Id.Value, 2)],
            "cancelled" => [(cancelled.Registration.Id.Value, 2)],
            "pendingCleared" => [(pending.Registration.Id.Value, null)],
            "zero" => [(b.Registration.Id.Value, 0)],
            "negative" => [(b.Registration.Id.Value, -1)],
            "aboveConfirmedCount" => [(b.Registration.Id.Value, 4)],
            "sameRankTwice" => [(a.Registration.Id.Value, 2), (b.Registration.Id.Value, 2)],
            "rankOfAnUnlistedRegistration" => [(b.Registration.Id.Value, 1)],
            _ => [(b.Registration.Id.Value, 2), (b.Registration.Id.Value, 3)],
        };

        var result = await Endpoints.SetSeedsAsync(
            tournament.Id,
            new RegistrationSeedsBody(seeds.Select(s => new RegistrationSeedBody(s.Id, s.Rank)).ToList()),
            h.Sender,
            CancellationToken.None);

        AssertProblem(result, StatusCodes.Status400BadRequest, code);
        Assert.Empty(h.Registrations.Writes);
        Assert.Empty(h.Registrations.RejectedWrites);
        Assert.Equal(before, await SnapshotAsync(h, tournament.Id, other.Id));
    }

    [Fact]
    public async Task Seeds_StatusChangedBetweenReadAndWrite_IsRefusedByTheStoreWithoutWriting()
    {
        var h = new RegistrationsTestHarness();
        var tournament = await h.TournamentAsync(await h.OwnOrganizationAsync());
        var a = h.SeedRegistration(tournament, RegistrationStatus.Confirmed);
        var b = h.SeedRegistration(tournament, RegistrationStatus.Confirmed);
        h.Registrations.BeforeNextWrite = () => h.Registrations.SeedChange(b.Registration.Id.Value, RegistrationStatus.Cancelled);

        var result = await SeedsAsync(h, tournament, (a, 1), (b, 2));

        AssertProblem(result, StatusCodes.Status400BadRequest, "registrations.seed_not_confirmed");
        Assert.Empty(h.Registrations.Writes);
        Assert.Equal(("seeds", "registrations.seed_not_confirmed"), Assert.Single(h.Registrations.RejectedWrites));
        Assert.Null(h.Registrations.Find(a.Registration.Id.Value)!.SeedRank);
    }

    [Fact]
    public async Task Seeds_AreClearedWhenTheRegistrationIsCancelled()
    {
        var h = new RegistrationsTestHarness();
        var tournament = await h.TournamentAsync(await h.OwnOrganizationAsync());
        var seeded = h.SeedRegistration(tournament, RegistrationStatus.Confirmed, 1);
        var other = h.SeedRegistration(tournament, RegistrationStatus.Confirmed, 2);

        var cancelled = Assert.IsType<Ok<TournamentRegistrationResponse>>(await Endpoints.CancelAsync(
            tournament.Id, seeded.Registration.Id.Value, null, h.Sender, CancellationToken.None)).Value!;

        Assert.Equal(("cancelled", (int?)null), (cancelled.Status, cancelled.SeedRank));
        Assert.Null(h.Registrations.Find(seeded.Registration.Id.Value)!.SeedRank);
        Assert.Equal(2, h.Registrations.Find(other.Registration.Id.Value)!.SeedRank);
    }

    [Fact]
    public async Task Seeds_ConfirmingAWaitlistedRegistration_StartsUnseeded()
    {
        var h = new RegistrationsTestHarness();
        var tournament = await h.TournamentAsync(await h.OwnOrganizationAsync());
        var waitlisted = h.SeedRegistration(tournament, RegistrationStatus.Waitlisted);

        var confirmed = Assert.IsType<Ok<TournamentRegistrationResponse>>(await Endpoints.ConfirmAsync(
            tournament.Id, waitlisted.Registration.Id.Value, null, h.Sender, CancellationToken.None)).Value!;

        Assert.Equal(("confirmed", (int?)null), (confirmed.Status, confirmed.SeedRank));
    }

    [Fact]
    public async Task Get_ReturnsTheSeedRank()
    {
        var h = new RegistrationsTestHarness();
        var tournament = await h.TournamentAsync(await h.OwnOrganizationAsync());
        var seeded = h.SeedRegistration(tournament, RegistrationStatus.Confirmed, 1);

        var read = Assert.IsType<Ok<TournamentRegistrationResponse>>(
            await Endpoints.GetAsync(tournament.Id, seeded.Registration.Id.Value, h.Sender, CancellationToken.None)).Value!;

        Assert.Equal(1, read.SeedRank);
    }

    [Fact]
    public async Task DrawParticipants_CarryEachRegistrationsSeedRank()
    {
        var h = new RegistrationsTestHarness();
        var tournament = await h.TournamentAsync(await h.OwnOrganizationAsync());
        var a = h.SeedRegistration(tournament, RegistrationStatus.Confirmed);
        var b = h.SeedRegistration(tournament, RegistrationStatus.Confirmed);
        var c = h.SeedRegistration(tournament, RegistrationStatus.Confirmed);
        await SeedsAsync(h, tournament, (a, 2), (c, 1));

        var participants = Assert.IsType<Ok<IReadOnlyList<DrawParticipantBody>>>(
            await Endpoints.DrawParticipantsAsync(tournament.Id, h.Sender, CancellationToken.None)).Value!;

        Assert.Equal(
            [(a.Registration.Id.Value.ToString(), (int?)2), (b.Registration.Id.Value.ToString(), null), (c.Registration.Id.Value.ToString(), 1)],
            participants.Select(p => (p.Id, p.SeedRank)));
    }

    // ---------- Helpers ----------

    private static Task<IResult> SeedsAsync(
        RegistrationsTestHarness h,
        TournamentAdminDto tournament,
        params (TournamentRegistrationDetails Registration, int? Rank)[] seeds) =>
        Endpoints.SetSeedsAsync(
            tournament.Id,
            new RegistrationSeedsBody(seeds.Select(s => new RegistrationSeedBody(s.Registration.Registration.Id.Value, s.Rank)).ToList()),
            h.Sender,
            CancellationToken.None);

    private static async Task<IReadOnlyList<TournamentRegistrationResponse>> ListAsync(RegistrationsTestHarness h, TournamentAdminDto tournament) =>
        Assert.IsType<Ok<TournamentRegistrationListResponse>>(
            await Endpoints.ListAsync(tournament.Id, null, h.Sender, CancellationToken.None)).Value!.Items;

    private static async Task<TournamentResponse> ReadTournamentAsync(RegistrationsTestHarness h, Guid id) =>
        Assert.IsType<Ok<TournamentResponse>>(
            await AdminTournamentsEndpointsExtensions.GetByIdAsync(id, h.Sender, CancellationToken.None)).Value!;

    /// <summary>Every stored registration of the tournaments with its status, seed and revision.</summary>
    private static async Task<string> SnapshotAsync(RegistrationsTestHarness h, params Guid[] tournamentIds)
    {
        var rows = new List<string>();
        foreach (var id in tournamentIds)
        {
            rows.AddRange((await h.Registrations.ListByTournamentAsync(id))
                .Select(d => $"{d.Registration.Id}:{d.Registration.Status}:{d.Registration.SeedRank}:{d.Registration.Revision}"));
        }

        return string.Join('|', rows);
    }
}
