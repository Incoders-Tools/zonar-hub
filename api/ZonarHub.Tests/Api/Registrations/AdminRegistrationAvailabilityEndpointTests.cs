using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using ZonarHub.Application.Features.TournamentRegistrations;
using ZonarHub.Domain.Registrations;
using ZonarHub.Tests.Application.Registrations;
using static ZonarHub.Tests.Api.Registrations.AdminPlayersEndpointTests;
using Endpoints = ZonarHub.ApiService.Endpoints.Admin.Circuit.Tournaments.AdminTournamentRegistrationsEndpointsExtensions;

namespace ZonarHub.Tests.Api.Registrations;

/// <summary>
/// Availability of a registration from the backoffice (S5 of registration-and-admin-polish): accepted on create, replaced or
/// cleared by <c>PUT …/availability</c>, returned on every registration, and validated against the tournament dates
/// (the harness tournament runs 2026-06-01..2026-06-02).
/// </summary>
public class AdminRegistrationAvailabilityEndpointTests
{
    private static readonly RegistrationAvailabilityBody Evenings = new(
        "available",
        [new AvailabilityWindowBody("2026-06-02", "18:00", "21:00"), new AvailabilityWindowBody("2026-06-01", "19:30", "22:00")]);

    public static TheoryData<RegistrationAvailabilityBody> InvalidBodies => new()
    {
        new RegistrationAvailabilityBody(null, []),
        new RegistrationAvailabilityBody("Available", []),
        new RegistrationAvailabilityBody("sometimes", []),
        new RegistrationAvailabilityBody("available", [null]),
        new RegistrationAvailabilityBody("available", [new AvailabilityWindowBody("2026-05-31", "10:00", "11:00")]),
        new RegistrationAvailabilityBody("available", [new AvailabilityWindowBody("2026-06-03", "10:00", "11:00")]),
        new RegistrationAvailabilityBody("available", [new AvailabilityWindowBody("2026-06-01", "11:00", "10:00")]),
        new RegistrationAvailabilityBody("available", [new AvailabilityWindowBody("2026-06-01", "10:00", "10:00")]),
        new RegistrationAvailabilityBody("available", [new AvailabilityWindowBody("01/06/2026", "10:00", "11:00")]),
        new RegistrationAvailabilityBody("available", [new AvailabilityWindowBody("2026-06-01", "9:00", "11:00")]),
        new RegistrationAvailabilityBody("available", [new AvailabilityWindowBody("2026-06-01", "10:00:00", "11:00")]),
        new RegistrationAvailabilityBody("available", [new AvailabilityWindowBody("2026-06-01", "10:00", "24:00")]),
        new RegistrationAvailabilityBody("available", [new AvailabilityWindowBody("2026-06-01", null, "11:00")]),
        new RegistrationAvailabilityBody(
            "unavailable",
            [new AvailabilityWindowBody("2026-06-01", "10:00", "12:00"), new AvailabilityWindowBody("2026-06-01", "11:59", "13:00")]),
        new RegistrationAvailabilityBody(
            "available",
            Enumerable.Range(0, 21).Select(i => (AvailabilityWindowBody?)new AvailabilityWindowBody("2026-06-01", $"{i:00}:00", $"{i:00}:30")).ToList()),
    };

    [Fact]
    public async Task Create_WithAvailability_StoresItAndReturnsTheWindowsInOrder()
    {
        var h = new RegistrationsTestHarness();
        var org = await h.OwnOrganizationAsync();
        var tournament = await h.TournamentAsync(org);

        var result = await Endpoints.CreateAsync(tournament.Id, Pair(h, org, Evenings), h.Sender, CancellationToken.None);

        var created = Assert.IsType<Created<TournamentRegistrationResponse>>(result).Value!;
        Assert.Equal(EveningsResponse, created.Availability, ResponseComparer.Instance);
        var fetched = Assert.IsType<Ok<TournamentRegistrationResponse>>(
            await Endpoints.GetAsync(tournament.Id, created.Id, h.Sender, CancellationToken.None)).Value!;
        Assert.Equal(EveningsResponse, fetched.Availability, ResponseComparer.Instance);
        var listed = Assert.IsType<Ok<TournamentRegistrationListResponse>>(
            await Endpoints.ListAsync(tournament.Id, null, h.Sender, CancellationToken.None)).Value!;
        Assert.Equal(EveningsResponse, Assert.Single(listed.Items).Availability, ResponseComparer.Instance);
    }

    [Fact]
    public async Task Create_WithoutAvailability_HasNullAvailability()
    {
        var h = new RegistrationsTestHarness();
        var org = await h.OwnOrganizationAsync();
        var tournament = await h.TournamentAsync(org);

        var result = await Endpoints.CreateAsync(tournament.Id, Pair(h, org, null), h.Sender, CancellationToken.None);

        Assert.Null(Assert.IsType<Created<TournamentRegistrationResponse>>(result).Value!.Availability);
    }

    [Theory]
    [MemberData(nameof(InvalidBodies))]
    public async Task Create_InvalidAvailability_IsBadRequestWithoutWriting(RegistrationAvailabilityBody availability)
    {
        var h = new RegistrationsTestHarness();
        var org = await h.OwnOrganizationAsync();
        var tournament = await h.TournamentAsync(org);

        var result = await Endpoints.CreateAsync(tournament.Id, Pair(h, org, availability), h.Sender, CancellationToken.None);

        AssertProblem(result, StatusCodes.Status400BadRequest, "registrations.invalid_availability");
        Assert.Equal("registrations.errors.invalid_availability", Assert.IsType<ProblemHttpResult>(result).ProblemDetails.Detail);
        Assert.Empty(h.Registrations.Writes);
        Assert.Empty(h.Registrations.RejectedWrites);
    }

    [Fact]
    public async Task SetAvailability_ReplacesItAtTheNextRevision_AndNullClearsIt()
    {
        var h = new RegistrationsTestHarness();
        var org = await h.OwnOrganizationAsync();
        var tournament = await h.TournamentAsync(org);
        var registration = h.SeedRegistration(tournament, RegistrationStatus.Confirmed);
        var id = registration.Registration.Id.Value;

        var set = await Endpoints.SetAvailabilityAsync(
            tournament.Id, id, new RegistrationAvailabilityUpdateBody(Evenings, 0), h.Sender, CancellationToken.None);

        var updated = Assert.IsType<Ok<TournamentRegistrationResponse>>(set).Value!;
        Assert.Equal(EveningsResponse, updated.Availability, ResponseComparer.Instance);
        Assert.Equal(("confirmed", 1), (updated.Status, updated.Revision));

        var cleared = await Endpoints.SetAvailabilityAsync(
            tournament.Id, id, new RegistrationAvailabilityUpdateBody(null), h.Sender, CancellationToken.None);

        var stored = Assert.IsType<Ok<TournamentRegistrationResponse>>(cleared).Value!;
        Assert.Null(stored.Availability);
        Assert.Equal(2, stored.Revision);
        Assert.Equal(["availability", "availability"], h.Registrations.Writes);
    }

    [Theory]
    [MemberData(nameof(InvalidBodies))]
    public async Task SetAvailability_InvalidAvailability_IsBadRequestWithoutWriting(RegistrationAvailabilityBody availability)
    {
        var h = new RegistrationsTestHarness();
        var org = await h.OwnOrganizationAsync();
        var tournament = await h.TournamentAsync(org);
        var registration = h.SeedRegistration(tournament, RegistrationStatus.Pending);

        var result = await Endpoints.SetAvailabilityAsync(
            tournament.Id, registration.Registration.Id.Value, new RegistrationAvailabilityUpdateBody(availability), h.Sender, CancellationToken.None);

        AssertProblem(result, StatusCodes.Status400BadRequest, "registrations.invalid_availability");
        Assert.Empty(h.Registrations.Writes);
        Assert.Equal(0, h.Registrations.Find(registration.Registration.Id.Value)!.Revision);
    }

    [Fact]
    public async Task SetAvailability_StaleRevision_IsConflictWithoutWriting()
    {
        var h = new RegistrationsTestHarness();
        var org = await h.OwnOrganizationAsync();
        var tournament = await h.TournamentAsync(org);
        var registration = h.SeedRegistration(tournament, RegistrationStatus.Pending);

        var result = await Endpoints.SetAvailabilityAsync(
            tournament.Id, registration.Registration.Id.Value, new RegistrationAvailabilityUpdateBody(Evenings, 3), h.Sender, CancellationToken.None);

        AssertProblem(result, StatusCodes.Status409Conflict, "registrations.concurrent_modification");
        Assert.Empty(h.Registrations.Writes);
        Assert.Null(h.Registrations.Find(registration.Registration.Id.Value)!.Availability);
    }

    [Fact]
    public async Task SetAvailability_RegistrationOfAnotherTournament_IsNotFound()
    {
        var h = new RegistrationsTestHarness();
        var org = await h.OwnOrganizationAsync();
        var tournament = await h.TournamentAsync(org);
        var other = h.SeedRegistration(await h.TournamentAsync(org), RegistrationStatus.Pending);

        var result = await Endpoints.SetAvailabilityAsync(
            tournament.Id, other.Registration.Id.Value, new RegistrationAvailabilityUpdateBody(Evenings), h.Sender, CancellationToken.None);

        AssertProblem(result, StatusCodes.Status404NotFound, "registrations.not_found");
        Assert.Empty(h.Registrations.Writes);
    }

    [Fact]
    public async Task Transition_KeepsTheAvailability()
    {
        var h = new RegistrationsTestHarness();
        var org = await h.OwnOrganizationAsync();
        var tournament = await h.TournamentAsync(org);
        var created = Assert.IsType<Created<TournamentRegistrationResponse>>(
            await Endpoints.CreateAsync(tournament.Id, Pair(h, org, Evenings), h.Sender, CancellationToken.None)).Value!;

        var confirmed = Assert.IsType<Ok<TournamentRegistrationResponse>>(
            await Endpoints.ConfirmAsync(tournament.Id, created.Id, null, h.Sender, CancellationToken.None)).Value!;

        Assert.Equal(EveningsResponse, confirmed.Availability, ResponseComparer.Instance);
    }

    private static RegistrationAvailabilityResponse EveningsResponse => new(
        "available",
        [new AvailabilityWindowResponse("2026-06-01", "19:30", "22:00"), new AvailabilityWindowResponse("2026-06-02", "18:00", "21:00")]);

    private static CreateRegistrationBody Pair(RegistrationsTestHarness h, Guid org, RegistrationAvailabilityBody? availability) => new(
        [new(1, h.SeedPlayer(org, "Ana", $"Gil {Guid.NewGuid():N}").Id.Value), new(2, h.SeedPlayer(org, "Bea", $"Paz {Guid.NewGuid():N}").Id.Value)],
        Availability: availability);

    /// <summary>Compares the kind and the windows by value (records with lists compare lists by reference).</summary>
    internal sealed class ResponseComparer : IEqualityComparer<RegistrationAvailabilityResponse?>
    {
        public static readonly ResponseComparer Instance = new();

        public bool Equals(RegistrationAvailabilityResponse? x, RegistrationAvailabilityResponse? y) =>
            x is null || y is null ? x is null && y is null : x.Kind == y.Kind && x.Windows.SequenceEqual(y.Windows);

        public int GetHashCode(RegistrationAvailabilityResponse? obj) => obj?.Kind.GetHashCode(StringComparison.Ordinal) ?? 0;
    }
}
