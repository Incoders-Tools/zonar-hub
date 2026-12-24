using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using ZonarHub.Application.Features.PublicRegistrations;
using ZonarHub.Application.Features.TournamentRegistrations;
using ZonarHub.Domain.Players;
using ZonarHub.Domain.Registrations;
using ZonarHub.Tests.Application.PublicRegistrations;
using static ZonarHub.Tests.Api.Registrations.AdminPlayersEndpointTests;
using static ZonarHub.Tests.Application.PublicRegistrations.PublicRegistrationsTestHarness;
using Endpoints = ZonarHub.ApiService.Endpoints.Public.PublicRegistrationsEndpointsExtensions;

namespace ZonarHub.Tests.Api.PublicRegistrations;

/// <summary>
/// The public registration additions of registration-and-admin-polish: availability on submit (S5), the player search
/// marks registered players and masks their email (S2, S4), and the contact email may be a chosen player's stored email,
/// never shown in full (S4, L3). The harness tournament runs 2026-06-01..2026-06-02.
/// </summary>
public class PublicRegistrationPolishEndpointTests
{
    private const string Contact = "contact@club.test";

    private static readonly RegistrationAvailabilityBody Evenings = new(
        "unavailable", [new AvailabilityWindowBody("2026-06-02", "18:00", "21:00"), new AvailabilityWindowBody("2026-06-01", "08:00", "10:00")]);

    // ---------- Availability ----------

    [Fact]
    public async Task Info_AlwaysRequestsTheAvailability()
    {
        var h = new PublicRegistrationsTestHarness();
        await h.TournamentAsync();

        var info = Assert.IsType<Ok<PublicRegistrationInfoResponse>>(
            await Endpoints.GetInfoAsync(Slug, new DefaultHttpContext(), h.Sender, CancellationToken.None)).Value!;

        Assert.True(info.AvailabilityRequested);
        using var document = JsonDocument.Parse(JsonSerializer.Serialize(info, new JsonSerializerOptions(JsonSerializerDefaults.Web)));
        Assert.True(document.RootElement.GetProperty("availabilityRequested").GetBoolean());
    }

    [Fact]
    public async Task Submit_WithAvailability_StoresItOnTheRegistration()
    {
        var h = new PublicRegistrationsTestHarness();
        await h.TournamentAsync();
        var code = await h.CodeAsync();

        var result = await Endpoints.SubmitAsync(Slug, Body(code, availability: Evenings), h.Sender, CancellationToken.None);

        var stored = h.R.Registrations.Find(Guid.Parse(Assert.IsType<Created<PublicRegistrationSubmittedResponse>>(result).Value!.Reference))!;
        Assert.Equal(AvailabilityKind.Unavailable, stored.Availability!.Kind);
        Assert.Equal(
            [("2026-06-01", "08:00", "10:00"), ("2026-06-02", "18:00", "21:00")],
            stored.Availability.Windows.Select(w => (w.Date.ToString("yyyy-MM-dd"), w.Start.ToString("HH:mm"), w.End.ToString("HH:mm"))));
    }

    [Fact]
    public async Task Submit_WithoutAvailability_StoresNone()
    {
        var h = new PublicRegistrationsTestHarness();
        await h.TournamentAsync();
        var code = await h.CodeAsync();

        var result = await Endpoints.SubmitAsync(Slug, Body(code), h.Sender, CancellationToken.None);

        Assert.Null(h.R.Registrations.Find(Guid.Parse(Assert.IsType<Created<PublicRegistrationSubmittedResponse>>(result).Value!.Reference))!.Availability);
    }

    [Theory]
    [InlineData("sometimes", "2026-06-01", "10:00", "11:00")]
    [InlineData("available", "2026-05-31", "10:00", "11:00")]
    [InlineData("available", "2026-06-03", "10:00", "11:00")]
    [InlineData("available", "2026-06-01", "11:00", "10:00")]
    [InlineData("available", "2026-06-01", "10:00", "10:00")]
    [InlineData("available", "1/6/2026", "10:00", "11:00")]
    public async Task Submit_InvalidAvailability_IsBadRequestWithoutWriting_AndKeepsTheCode(string kind, string date, string start, string end)
    {
        var h = new PublicRegistrationsTestHarness();
        await h.TournamentAsync();
        var code = await h.CodeAsync();
        var before = h.StoreSnapshot();

        var result = await Endpoints.SubmitAsync(
            Slug, Body(code, availability: new RegistrationAvailabilityBody(kind, [new AvailabilityWindowBody(date, start, end)])), h.Sender, CancellationToken.None);

        AssertProblem(result, StatusCodes.Status400BadRequest, "public_registrations.invalid_availability");
        Assert.Equal("public_registrations.errors.invalid_availability", Assert.IsType<ProblemHttpResult>(result).ProblemDetails.Detail);
        Assert.Equal(before, h.StoreSnapshot());
        Assert.IsType<Created<PublicRegistrationSubmittedResponse>>(await Endpoints.SubmitAsync(Slug, Body(code), h.Sender, CancellationToken.None));
    }

    [Fact]
    public async Task Submit_OverlappingOrTooManyWindows_AreInvalid()
    {
        var h = new PublicRegistrationsTestHarness();
        await h.TournamentAsync();
        var code = await h.CodeAsync();
        var overlapping = new RegistrationAvailabilityBody(
            "available", [new AvailabilityWindowBody("2026-06-01", "10:00", "12:00"), new AvailabilityWindowBody("2026-06-01", "11:00", "13:00")]);
        var tooMany = new RegistrationAvailabilityBody(
            "available", Enumerable.Range(0, 21).Select(i => (AvailabilityWindowBody?)new AvailabilityWindowBody("2026-06-01", $"{i:00}:00", $"{i:00}:30")).ToList());

        foreach (var availability in new[] { overlapping, tooMany })
            AssertProblem(
                await Endpoints.SubmitAsync(Slug, Body(code, availability: availability), h.Sender, CancellationToken.None),
                StatusCodes.Status400BadRequest,
                "public_registrations.invalid_availability");

        Assert.Empty(h.R.Registrations.Writes);
    }

    [Fact]
    public async Task Submit_InvalidAvailabilityAndAWrongCode_IsTheAvailabilityError()
    {
        var h = new PublicRegistrationsTestHarness();
        await h.TournamentAsync();
        await h.CodeAsync();

        var result = await Endpoints.SubmitAsync(
            Slug, Body("999999", availability: new RegistrationAvailabilityBody("never", [])), h.Sender, CancellationToken.None);

        AssertProblem(result, StatusCodes.Status400BadRequest, "public_registrations.invalid_availability");
    }

    // ---------- Player search ----------

    [Fact]
    public async Task Search_MarksPlayersInAPendingConfirmedOrWaitlistedRegistrationOfTheTournament()
    {
        var h = new PublicRegistrationsTestHarness();
        var tournament = await h.TournamentAsync();
        var other = await h.TournamentAsync(slug: "other-cup-abc123");
        var pending = h.SeedPlayer("Ana", "Pending");
        var confirmed = h.SeedPlayer("Ana", "Confirmed");
        var waitlisted = h.SeedPlayer("Ana", "Waitlisted");
        var rejected = h.SeedPlayer("Ana", "Rejected");
        var cancelled = h.SeedPlayer("Ana", "Cancelled");
        var elsewhere = h.SeedPlayer("Ana", "Elsewhere");
        var free = h.SeedPlayer("Ana", "Free");
        h.R.SeedRegistration(tournament, RegistrationStatus.Pending, pending, h.SeedPlayer("Zoe", "One"));
        h.R.SeedRegistration(tournament, RegistrationStatus.Confirmed, confirmed, h.SeedPlayer("Zoe", "Two"));
        h.R.SeedRegistration(tournament, RegistrationStatus.Waitlisted, waitlisted, h.SeedPlayer("Zoe", "Three"));
        h.R.SeedRegistration(tournament, RegistrationStatus.Rejected, rejected, h.SeedPlayer("Zoe", "Four"));
        h.R.SeedRegistration(tournament, RegistrationStatus.Cancelled, cancelled, h.SeedPlayer("Zoe", "Five"));
        h.R.SeedRegistration(other, RegistrationStatus.Confirmed, elsewhere, h.SeedPlayer("Zoe", "Six"));

        var found = await SearchAsync(h, "ana");

        Assert.Equal(
            [("Ana Cancelled", false), ("Ana Confirmed", true), ("Ana Elsewhere", false), ("Ana Free", false), ("Ana Pending", true), ("Ana Rejected", false), ("Ana Waitlisted", true)],
            found.Items.Select(i => (i.DisplayName, i.AlreadyRegistered)));
        Assert.DoesNotContain(found.Items, i => i.Id == free.Id.Value && i.AlreadyRegistered);
    }

    [Theory]
    [InlineData("ana@club.test", "a•••@club.test")]
    [InlineData("Z@Example.COM", "z•••@example.com")]
    [InlineData(null, null)]
    public async Task Search_MasksTheEmail_AndNeverReturnsItInFull(string? email, string? masked)
    {
        var h = new PublicRegistrationsTestHarness();
        await h.TournamentAsync();
        h.SeedPlayer("Ana", "Gil", email);

        var found = await SearchAsync(h, "ana");

        var item = Assert.Single(found.Items);
        Assert.Equal(masked, item.MaskedEmail);
        var json = JsonSerializer.Serialize(found, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        if (email is not null)
            Assert.DoesNotContain(Player.NormalizeEmail(email)!, json, StringComparison.OrdinalIgnoreCase);
        using var document = JsonDocument.Parse(json);
        Assert.Equal(
            ["id", "displayName", "clubName", "categoryName", "genderKey", "alreadyRegistered", "maskedEmail"],
            document.RootElement.GetProperty("items")[0].EnumerateObject().Select(p => p.Name));
    }

    // ---------- Contact email from a chosen player ----------

    [Fact]
    public async Task SendCode_ToAChosenPlayer_SendsTheCodeToItsStoredEmail_WithTheSameResponse()
    {
        var h = new PublicRegistrationsTestHarness();
        var tournament = await h.TournamentAsync();
        var ana = h.SeedPlayer("Ana", "Gil", " Ana@Club.test ");

        var result = await Endpoints.SendCodeAsync(Slug, new PublicRegistrationCodeBody(null, ana.Id.Value), h.Sender, CancellationToken.None);

        Assert.Equal(new PublicRegistrationCodeResponse(900, 60), Assert.IsType<Accepted<PublicRegistrationCodeResponse>>(result).Value);
        Assert.Equal("ana@club.test", Assert.Single(h.Email.Sent).To);
        Assert.Equal($"public-registration-code:{tournament.Id:N}:ana@club.test", Assert.Single(h.Cache.Sets).Key);
    }

    [Fact]
    public async Task SendCode_PlayerIdAndAnEmail_UsesThePlayersStoredEmail()
    {
        var h = new PublicRegistrationsTestHarness();
        await h.TournamentAsync();
        var ana = h.SeedPlayer("Ana", "Gil", "ana@club.test");

        await Endpoints.SendCodeAsync(Slug, new PublicRegistrationCodeBody("other@club.test", ana.Id.Value), h.Sender, CancellationToken.None);

        Assert.Equal("ana@club.test", Assert.Single(h.Email.Sent).To);
    }

    [Theory]
    [InlineData("unknown")]
    [InlineData("noEmail")]
    [InlineData("inactive")]
    [InlineData("pendingApproval")]
    [InlineData("rejected")]
    [InlineData("otherOrganization")]
    public async Task SendCode_PlayerWithoutAUsableEmail_IsConflictWithoutSending(string cause)
    {
        var h = new PublicRegistrationsTestHarness();
        await h.TournamentAsync();
        var player = UnusableContact(h, cause);

        var result = await Endpoints.SendCodeAsync(Slug, new PublicRegistrationCodeBody(null, player), h.Sender, CancellationToken.None);

        AssertProblem(result, StatusCodes.Status409Conflict, "public_registrations.contact_player_unavailable");
        Assert.Equal("public_registrations.errors.contact_player_unavailable", Assert.IsType<ProblemHttpResult>(result).ProblemDetails.Detail);
        Assert.Empty(h.Email.Sent);
        Assert.Empty(h.Cache.Entries);
        Assert.DoesNotContain("@", JsonSerializer.Serialize(Assert.IsType<ProblemHttpResult>(result).ProblemDetails), StringComparison.Ordinal);
    }

    [Fact]
    public async Task SendCode_ToAChosenPlayer_KeepsTheClosedWindowAndTheCooldown()
    {
        var h = new PublicRegistrationsTestHarness();
        var tournament = await h.TournamentAsync();
        var ana = h.SeedPlayer("Ana", "Gil", "ana@club.test");
        await Endpoints.SendCodeAsync(Slug, new PublicRegistrationCodeBody(null, ana.Id.Value), h.Sender, CancellationToken.None);

        var again = await Endpoints.SendCodeAsync(Slug, new PublicRegistrationCodeBody("ana@club.test"), h.Sender, CancellationToken.None);
        await h.R.Tournaments.Tournaments.SetRegistrationsClosedAsync(tournament.Id, true, ZonarHub.Tests.Application.Registrations.RegistrationsTestHarness.Now);
        var closed = await Endpoints.SendCodeAsync(Slug, new PublicRegistrationCodeBody(null, Guid.NewGuid()), h.Sender, CancellationToken.None);

        AssertProblem(again, StatusCodes.Status429TooManyRequests, "public_registrations.code_cooldown");
        AssertProblem(closed, StatusCodes.Status409Conflict, "public_registrations.closed");
        Assert.Single(h.Email.Sent);
    }

    [Fact]
    public async Task Submit_ContactPlayerId_UsesItsStoredEmailForTheCodeAndTheRegistration()
    {
        var h = new PublicRegistrationsTestHarness();
        await h.TournamentAsync();
        var ana = h.SeedPlayer("Ana", "Gil", "ana@club.test");
        await Endpoints.SendCodeAsync(Slug, new PublicRegistrationCodeBody(null, ana.Id.Value), h.Sender, CancellationToken.None);
        var code = h.Templates.Composed[^1].Variables!["code"];

        var result = await Endpoints.SubmitAsync(
            Slug,
            new PublicRegistrationBody(null, code, [new PublicParticipantBody(1, null, null, PlayerId: ana.Id.Value), Typed(2, "Bea", "Paz")], ContactPlayerId: ana.Id.Value),
            h.Sender,
            CancellationToken.None);

        var submitted = Assert.IsType<Created<PublicRegistrationSubmittedResponse>>(result).Value!;
        Assert.Equal("ana@club.test", h.R.Registrations.Find(Guid.Parse(submitted.Reference))!.ContactEmail);
        Assert.DoesNotContain("ana@club.test", JsonSerializer.Serialize(submitted), StringComparison.OrdinalIgnoreCase);
        Assert.Empty(h.Cache.Entries);
    }

    [Fact]
    public async Task Submit_ContactPlayerId_WithTheCodeOfAnotherEmail_IsInvalidCode()
    {
        var h = new PublicRegistrationsTestHarness();
        await h.TournamentAsync();
        var ana = h.SeedPlayer("Ana", "Gil", "ana@club.test");
        var code = await h.CodeAsync(Contact);

        var result = await Endpoints.SubmitAsync(
            Slug,
            new PublicRegistrationBody(Contact, code, [new PublicParticipantBody(1, null, null, PlayerId: ana.Id.Value), Typed(2, "Bea", "Paz")], ContactPlayerId: ana.Id.Value),
            h.Sender,
            CancellationToken.None);

        AssertProblem(result, StatusCodes.Status400BadRequest, "public_registrations.invalid_code");
        Assert.Empty(h.R.Registrations.Writes);
    }

    [Fact]
    public async Task Submit_ContactPlayerIdThatIsNotAChosenParticipant_IsConflictWithoutWriting()
    {
        var h = new PublicRegistrationsTestHarness();
        await h.TournamentAsync();
        var ana = h.SeedPlayer("Ana", "Gil", "ana@club.test");
        var bea = h.SeedPlayer("Bea", "Paz", "bea@club.test");
        await Endpoints.SendCodeAsync(Slug, new PublicRegistrationCodeBody(null, ana.Id.Value), h.Sender, CancellationToken.None);
        var code = h.Templates.Composed[^1].Variables!["code"];
        var before = h.StoreSnapshot();

        var result = await Endpoints.SubmitAsync(
            Slug,
            new PublicRegistrationBody(null, code, [new PublicParticipantBody(1, null, null, PlayerId: bea.Id.Value), Typed(2, "Cleo", "Sol")], ContactPlayerId: ana.Id.Value),
            h.Sender,
            CancellationToken.None);

        AssertProblem(result, StatusCodes.Status409Conflict, "public_registrations.contact_player_unavailable");
        Assert.Equal(before, h.StoreSnapshot());
    }

    [Theory]
    [InlineData("noEmail")]
    [InlineData("inactive")]
    [InlineData("pendingApproval")]
    [InlineData("otherOrganization")]
    public async Task Submit_ContactPlayerWithoutAUsableEmail_IsConflictWithoutWriting(string cause)
    {
        var h = new PublicRegistrationsTestHarness();
        await h.TournamentAsync();
        var player = UnusableContact(h, cause);
        var code = await h.CodeAsync();
        var before = h.StoreSnapshot();

        var result = await Endpoints.SubmitAsync(
            Slug,
            new PublicRegistrationBody(Contact, code, [new PublicParticipantBody(1, null, null, PlayerId: player), Typed(2, "Bea", "Paz")], ContactPlayerId: player),
            h.Sender,
            CancellationToken.None);

        AssertProblem(result, StatusCodes.Status409Conflict, "public_registrations.contact_player_unavailable");
        Assert.Equal(before, h.StoreSnapshot());
    }

    [Fact]
    public async Task Submit_ContactEmailWithoutContactPlayerId_KeepsWorkingAsBefore()
    {
        var h = new PublicRegistrationsTestHarness();
        await h.TournamentAsync();
        var code = await h.CodeAsync();

        var result = await Endpoints.SubmitAsync(Slug, Body(code), h.Sender, CancellationToken.None);

        var submitted = Assert.IsType<Created<PublicRegistrationSubmittedResponse>>(result).Value!;
        Assert.Equal(Contact, h.R.Registrations.Find(Guid.Parse(submitted.Reference))!.ContactEmail);
    }

    // ---------- Helpers ----------

    /// <summary>A player id the contact options must refuse, for <paramref name="cause"/>.</summary>
    private static Guid UnusableContact(PublicRegistrationsTestHarness h, string cause) => cause switch
    {
        "unknown" => Guid.NewGuid(),
        "noEmail" => h.SeedPlayer("Ana", "Gil").Id.Value,
        "inactive" => h.SeedPlayer("Ana", "Gil", "ana@club.test", isActive: false).Id.Value,
        "pendingApproval" => h.SeedPlayer("Ana", "Gil", "ana@club.test", status: PlayerStatus.PendingApproval).Id.Value,
        "rejected" => h.SeedPlayer("Ana", "Gil", "ana@club.test", status: PlayerStatus.Rejected).Id.Value,
        _ => h.SeedPlayer("Ana", "Gil", "ana@club.test", organization: Guid.NewGuid()).Id.Value,
    };

    private static PublicParticipantBody Typed(int slot, string first, string last) => new(slot, first, last, $"{first.ToLowerInvariant()}@club.test");

    private static PublicRegistrationBody Body(string code, RegistrationAvailabilityBody? availability = null) =>
        new(Contact, code, [Typed(1, "Ana", "Gil"), Typed(2, "Bea", "Paz")], Availability: availability);

    private static async Task<PublicPlayerSearchResponse> SearchAsync(PublicRegistrationsTestHarness h, string q) =>
        Assert.IsType<Ok<PublicPlayerSearchResponse>>(
            await Endpoints.SearchPlayersAsync(Slug, q, new DefaultHttpContext(), h.Sender, CancellationToken.None)).Value!;
}
