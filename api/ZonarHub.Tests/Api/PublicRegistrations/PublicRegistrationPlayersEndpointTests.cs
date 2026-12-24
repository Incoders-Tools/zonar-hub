using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using ZonarHub.Application.Features.PublicRegistrations;
using ZonarHub.Domain.Players;
using ZonarHub.Domain.Registrations;
using ZonarHub.Tests.Application.PublicRegistrations;
using static ZonarHub.Tests.Api.Registrations.AdminPlayersEndpointTests;
using static ZonarHub.Tests.Application.PublicRegistrations.PublicRegistrationsTestHarness;
using static ZonarHub.Tests.Application.Registrations.RegistrationsTestHarness;
using Endpoints = ZonarHub.ApiService.Endpoints.Public.PublicRegistrationsEndpointsExtensions;

namespace ZonarHub.Tests.Api.PublicRegistrations;

/// <summary>
/// Public submit with players chosen from the search (<c>{ playerId }</c>), typed participants that become players
/// pending approval, and the tournament's category tolerance (S2, S4 of registration-experience).
/// </summary>
public class PublicRegistrationPlayersEndpointTests
{
    private const string Contact = "contact@club.test";

    [Fact]
    public async Task Submit_ChosenPlayer_RegistersTheStoredPlayer_WithoutWritingIt()
    {
        var h = new PublicRegistrationsTestHarness();
        await h.TournamentAsync(genderId: Female);
        var ana = h.SeedPlayer("Ana", "Gil", email: "ana@club.test", gender: Female);
        var before = JsonSerializer.Serialize(h.R.Players.Find(ana.Id));

        var submitted = Created(await SubmitAsync(
            h, await h.CodeAsync(), Chosen(1, ana.Id), Typed(2, "Bea", "Paz", "bea@club.test") with { GenderId = Female }));

        var stored = h.R.Registrations.Find(Guid.Parse(submitted.Reference))!;
        Assert.Equal(ana.Id, stored.Participants[0].PlayerId);
        Assert.Equal(before, JsonSerializer.Serialize(h.R.Players.Find(ana.Id)));
        Assert.Equal([$"add:{stored.Participants[1].PlayerId}"], h.R.Players.Writes);
    }

    [Fact]
    public async Task Submit_ChosenPlayer_IgnoresTheTypedFieldsSentWithIt()
    {
        var h = new PublicRegistrationsTestHarness();
        await h.TournamentAsync();
        var ana = h.SeedPlayer("Ana", "Gil");

        var submitted = Created(await SubmitAsync(
            h,
            await h.CodeAsync(),
            new PublicParticipantBody(1, " ", null, "not-an-email", GenderId: Guid.NewGuid(), PlayerId: ana.Id.Value),
            Typed(2, "Bea", "Paz", "bea@club.test")));

        Assert.Equal(ana.Id, h.R.Registrations.Find(Guid.Parse(submitted.Reference))!.Participants[0].PlayerId);
        Assert.Equal(("Ana", (string?)null), (h.R.Players.Find(ana.Id)!.FirstName, h.R.Players.Find(ana.Id)!.Email));
    }

    public static TheoryData<string> UnavailableChoices => new()
    {
        "unknown",
        "otherOrganization",
        "inactive",
        "pendingApproval",
        "rejected",
        "storedGenderMismatch",
        "alreadyRegistered",
    };

    [Theory]
    [MemberData(nameof(UnavailableChoices))]
    public async Task Submit_ChosenPlayerThatCannotRegister_IsTheGenericConflictWithoutWriting(string cause)
    {
        var h = new PublicRegistrationsTestHarness();
        var tournament = await h.TournamentAsync(genderId: Female);
        var player = cause switch
        {
            "otherOrganization" => h.SeedPlayer("Ana", "Gil", gender: Female, organization: Guid.NewGuid()),
            "inactive" => h.SeedPlayer("Ana", "Gil", gender: Female, isActive: false),
            "pendingApproval" => h.SeedPlayer("Ana", "Gil", gender: Female, status: PlayerStatus.PendingApproval),
            "rejected" => h.SeedPlayer("Ana", "Gil", gender: Female, status: PlayerStatus.Rejected),
            "storedGenderMismatch" => h.SeedPlayer("Ana", "Gil", gender: Male),
            _ => h.SeedPlayer("Ana", "Gil", gender: Female),
        };
        if (cause == "alreadyRegistered")
            h.R.SeedRegistration(tournament, RegistrationStatus.Pending, player, h.SeedPlayer("Flor", "Luz"));
        var chosen = cause == "unknown" ? new PlayerId(Guid.NewGuid()) : player.Id;
        var code = await h.CodeAsync();
        var before = h.StoreSnapshot();

        var result = await SubmitAsync(h, code, Chosen(1, chosen), Typed(2, "Bea", "Paz", "bea@club.test") with { GenderId = Female });

        AssertProblem(result, StatusCodes.Status409Conflict, "public_registrations.participant_unavailable");
        Assert.Equal(before, h.StoreSnapshot());
    }

    [Fact]
    public async Task Submit_SameChosenPlayerInTwoSlots_IsADuplicateWithoutWriting()
    {
        var h = new PublicRegistrationsTestHarness();
        await h.TournamentAsync();
        var ana = h.SeedPlayer("Ana", "Gil");
        var code = await h.CodeAsync();
        var before = h.StoreSnapshot();

        var result = await SubmitAsync(h, code, Chosen(1, ana.Id), Chosen(2, ana.Id));

        AssertProblem(result, StatusCodes.Status400BadRequest, "registrations.duplicate_player");
        Assert.Equal(before, h.StoreSnapshot());
    }

    [Fact]
    public async Task Submit_ChosenPlayerAlsoTypedByEmail_IsTheGenericConflict()
    {
        var h = new PublicRegistrationsTestHarness();
        await h.TournamentAsync();
        var ana = h.SeedPlayer("Ana", "Gil", email: "ana@club.test");
        var code = await h.CodeAsync();
        var before = h.StoreSnapshot();

        var result = await SubmitAsync(h, code, Chosen(1, ana.Id), Typed(2, "Ana", "Gil", "ANA@club.test"));

        AssertProblem(result, StatusCodes.Status409Conflict, "public_registrations.participant_unavailable");
        Assert.Equal(before, h.StoreSnapshot());
    }

    [Fact]
    public async Task Submit_TypedNewParticipants_BecomePlayersPendingApproval_WithTheTypedData()
    {
        var h = new PublicRegistrationsTestHarness();
        await h.TournamentAsync();

        var submitted = Created(await SubmitAsync(
            h,
            await h.CodeAsync(),
            new PublicParticipantBody(1, "Eva", "Sol", "eva@club.test", "+54 11", "40111222", new DateOnly(1995, 2, 3), Female, Fourth, "Sur"),
            Typed(2, "Bea", "Paz", "bea@club.test")));

        var players = h.R.Registrations.Find(Guid.Parse(submitted.Reference))!.Participants.Select(p => h.R.Players.Find(p.PlayerId)!).ToList();
        Assert.All(players, p => Assert.Equal((PlayerStatus.PendingApproval, (DateTime?)Now, true), (p.Status, p.PendingSinceUtc, p.IsActive)));
        Assert.Equal(
            ("Eva", "Sol", "eva@club.test", "+54 11", "40111222", (DateOnly?)new DateOnly(1995, 2, 3), (Guid?)Female, (Guid?)Fourth, "Sur"),
            (players[0].FirstName, players[0].LastName, players[0].Email, players[0].Phone, players[0].DocumentId, players[0].BirthDate, players[0].GenderId, players[0].CategoryId, players[0].Club));
    }

    [Fact]
    public async Task Submit_TypedParticipantOfAStoredPlayer_ReusesIt_PendingIncluded_AndKeepsItsStatus()
    {
        var h = new PublicRegistrationsTestHarness();
        await h.TournamentAsync();
        var active = h.SeedPlayer("Ana", "Gil", email: "ana@club.test");
        var pending = h.SeedPlayer("Bea", "Paz", documentId: "30111222", status: PlayerStatus.PendingApproval);

        var submitted = Created(await SubmitAsync(
            h, await h.CodeAsync(), Typed(1, "Ana", "Gil", "ana@club.test"), Typed(2, "Bea", "Paz", document: "30111222")));

        var stored = h.R.Registrations.Find(Guid.Parse(submitted.Reference))!;
        Assert.Equal([active.Id, pending.Id], stored.Participants.Select(p => p.PlayerId));
        Assert.Empty(h.R.Players.Writes);
        Assert.Equal((PlayerStatus.Active, PlayerStatus.PendingApproval), (h.R.Players.Find(active.Id)!.Status, h.R.Players.Find(pending.Id)!.Status));
    }

    [Fact]
    public async Task Submit_TypedParticipantOfARejectedPlayer_IsTheGenericConflict()
    {
        var h = new PublicRegistrationsTestHarness();
        await h.TournamentAsync();
        h.SeedPlayer("Ana", "Gil", email: "ana@club.test", status: PlayerStatus.Rejected);
        var code = await h.CodeAsync();
        var before = h.StoreSnapshot();

        var result = await SubmitAsync(h, code, Typed(1, "Ana", "Gil", "ana@club.test"), Typed(2, "Bea", "Paz", "bea@club.test"));

        AssertProblem(result, StatusCodes.Status409Conflict, "public_registrations.participant_unavailable");
        Assert.Equal(before, h.StoreSnapshot());
    }

    [Theory]
    [InlineData(0, "third", "registrations.category_out_of_range")]
    [InlineData(0, "fourth", null)]
    [InlineData(1, "third", null)]
    [InlineData(1, "sixth", "registrations.category_out_of_range")]
    [InlineData(3, "sixth", null)]
    public async Task Submit_TypedCategory_IsCheckedWithTheTournamentsTolerance(int tolerance, string category, string? code)
    {
        var h = new PublicRegistrationsTestHarness();
        await h.TournamentAsync(categoryId: Fourth, categoryTolerance: tolerance);
        var typedCategory = category switch { "third" => Third, "sixth" => Sixth, _ => Fourth };
        var codeSent = await h.CodeAsync();
        var before = h.StoreSnapshot();

        var result = await SubmitAsync(
            h, codeSent, Typed(1, "Ana", "Gil", "ana@club.test") with { CategoryId = typedCategory }, Typed(2, "Bea", "Paz", "bea@club.test") with { CategoryId = Fourth });

        if (code is null)
        {
            Created(result);
            return;
        }

        AssertProblem(result, StatusCodes.Status400BadRequest, code);
        Assert.Equal(before, h.StoreSnapshot());
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    public async Task Submit_ChosenPlayerCategory_IsCheckedWithTheTournamentsTolerance(int tolerance, bool eligible)
    {
        var h = new PublicRegistrationsTestHarness();
        await h.TournamentAsync(categoryId: Fourth, categoryTolerance: tolerance);
        var ana = h.SeedPlayer("Ana", "Gil", category: Third);

        var result = await SubmitAsync(h, await h.CodeAsync(), Chosen(1, ana.Id), Typed(2, "Bea", "Paz", "bea@club.test") with { CategoryId = Fourth });

        if (eligible)
            Created(result);
        else
            AssertProblem(result, StatusCodes.Status409Conflict, "public_registrations.participant_unavailable");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    public async Task Info_CarriesTheTournamentsTolerance(int tolerance)
    {
        var h = new PublicRegistrationsTestHarness();
        await h.TournamentAsync(categoryTolerance: tolerance);

        var info = Assert.IsType<Ok<PublicRegistrationInfoResponse>>(
            await Endpoints.GetInfoAsync(Slug, new DefaultHttpContext(), h.Sender, CancellationToken.None)).Value!;

        Assert.Equal(tolerance, info.CategoryTolerance);
    }

    private static PublicParticipantBody Chosen(int slot, PlayerId id) => new(slot, null, null, PlayerId: id.Value);

    private static PublicParticipantBody Typed(int slot, string first, string last, string? email = null, string? document = null) =>
        new(slot, first, last, email, null, document);

    private static Task<IResult> SubmitAsync(PublicRegistrationsTestHarness h, string code, params PublicParticipantBody[] participants) =>
        Endpoints.SubmitAsync(Slug, new PublicRegistrationBody(Contact, code, participants), h.Sender, CancellationToken.None);

    private static PublicRegistrationSubmittedResponse Created(IResult result) =>
        Assert.IsType<Created<PublicRegistrationSubmittedResponse>>(result).Value!;
}
