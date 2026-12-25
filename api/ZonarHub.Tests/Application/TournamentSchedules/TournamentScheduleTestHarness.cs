using MediatR;
using ZonarHub.Application.Abstractions;
using ZonarHub.Application.Features.TournamentSchedules;
using ZonarHub.Domain.Courts;
using ZonarHub.Domain.Organizations;
using ZonarHub.Domain.Players;
using ZonarHub.Domain.Registrations;
using ZonarHub.Domain.Scheduling;
using ZonarHub.Tests.Application.Registrations;
using ZonarHub.Tests.Application.TournamentDraws;

namespace ZonarHub.Tests.Application.TournamentSchedules;

/// <summary>
/// Wires the real schedule handlers to the draw harness (tournaments, draws, complexes, courts), an in-memory registration
/// store and an in-memory schedule store.
/// </summary>
internal sealed class TournamentScheduleTestHarness
{
    public TournamentScheduleTestHarness()
    {
        Draw = new TournamentDrawsTestHarness();
        Schedules = new InMemoryTournamentScheduleRepository();
        Players = new InMemoryPlayerRepository();
        Registrations = new InMemoryTournamentRegistrationRepository(
            Players, Draw.Tournaments.Tournaments, TournamentDrawsTestHarness.Now, new InMemoryTeamRepository());
        var u = Draw.Tournaments.Users;
        var t = Draw.Tournaments.Tournaments;
        GetSlots = new GetTournamentCourtSlotsHandler(u.CurrentUser, u.Users, u.Organizations, t, Draw.Draws, Schedules, Registrations, Draw.Courts, Draw.Complexes);
        ReplaceSlots = new ReplaceTournamentCourtSlotsHandler(u.CurrentUser, u.Users, u.Organizations, t, Draw.Draws, Schedules, Registrations, Draw.Courts, Draw.Complexes);
        Get = new GetTournamentScheduleHandler(u.CurrentUser, u.Users, u.Organizations, t, Draw.Draws, Schedules, Registrations, Draw.Courts, Draw.Complexes);
        Generate = new GenerateTournamentScheduleHandler(u.CurrentUser, u.Users, u.Organizations, t, Draw.Draws, Schedules, Registrations, Draw.Courts, Draw.Complexes);
        Update = new UpdateTournamentScheduleEntryHandler(u.CurrentUser, u.Users, u.Organizations, t, Draw.Draws, Schedules, Registrations, Draw.Courts, Draw.Complexes);
        Delete = new DeleteTournamentScheduleEntryHandler(u.CurrentUser, u.Users, u.Organizations, t, Draw.Draws, Schedules, Registrations, Draw.Courts, Draw.Complexes);
        Sender = new HandlerSender(this);
    }

    public TournamentDrawsTestHarness Draw { get; }
    public InMemoryTournamentScheduleRepository Schedules { get; }
    public InMemoryPlayerRepository Players { get; }
    public InMemoryTournamentRegistrationRepository Registrations { get; }
    public GetTournamentCourtSlotsHandler GetSlots { get; }
    public ReplaceTournamentCourtSlotsHandler ReplaceSlots { get; }
    public GetTournamentScheduleHandler Get { get; }
    public GenerateTournamentScheduleHandler Generate { get; }
    public UpdateTournamentScheduleEntryHandler Update { get; }
    public DeleteTournamentScheduleEntryHandler Delete { get; }
    public ISender Sender { get; }

    /// <summary>
    /// An own tournament (2026-06-01 to 2026-06-02) at a complex whose two active courts are "Cancha 2" (created first)
    /// and "Cancha 1", plus a court of another complex the tournament cannot use.
    /// </summary>
    public async Task<(TournamentAdminDto Tournament, Court First, Court Second, Court Foreign)> TournamentWithCourtsAsync(
        int matchDurationMinutes = 90)
    {
        var tournament = await Draw.OwnTournamentAsync();
        var complex = await Draw.SeedComplexAsync(tournament.OrganizationId);
        var second = await Draw.SeedCourtAsync(complex, "Cancha 2");
        var first = await Draw.SeedCourtAsync(complex, "Cancha 1");
        var foreign = await Draw.SeedCourtAsync(await Draw.SeedComplexAsync(tournament.OrganizationId, "Otro club"), "Cancha 9");
        var placed = await Draw.AtComplexAsync(tournament, complex);
        placed = await Draw.Tournaments.Tournaments.UpdateAsync(placed with { MatchDurationMinutes = matchDurationMinutes });
        return (placed, first, second, foreign);
    }

    /// <summary>A confirmed registration of two new players with this availability.</summary>
    public async Task<Guid> RegistrationWithAvailabilityAsync(TournamentAdminDto tournament, RegistrationAvailability availability)
    {
        var seeded = Registrations.Seed(
            tournament,
            RegistrationStatus.Confirmed,
            [SeedPlayer(tournament.OrganizationId, "Ana"), SeedPlayer(tournament.OrganizationId, "Bea")]);
        await Registrations.SetAvailabilityAsync(
            new TournamentRegistrationVersion(seeded.Registration.Id, seeded.Registration.Revision), availability);
        return seeded.Registration.Id.Value;
    }

    private Player SeedPlayer(Guid organizationId, string firstName)
    {
        var player = Player.Reconstitute(
            PlayerId.New(),
            new OrganizationId(organizationId),
            null,
            new PlayerDetails(firstName, $"Gil {Guid.NewGuid():N}", null, null, null, null, null, null, null),
            true,
            TournamentDrawsTestHarness.Now,
            TournamentDrawsTestHarness.Now,
            PlayerStatus.Active,
            null);
        Players.Seed(player);
        return player;
    }

    /// <summary>Routes each schedule request to the matching real handler.</summary>
    private sealed class HandlerSender(TournamentScheduleTestHarness h) : ISender
    {
        public async Task<TResponse> Send<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken = default)
        {
            object result = request switch
            {
                GetTournamentCourtSlotsQuery query => await h.GetSlots.Handle(query, cancellationToken),
                ReplaceTournamentCourtSlotsCommand command => await h.ReplaceSlots.Handle(command, cancellationToken),
                GetTournamentScheduleQuery query => await h.Get.Handle(query, cancellationToken),
                GenerateTournamentScheduleCommand command => await h.Generate.Handle(command, cancellationToken),
                UpdateTournamentScheduleEntryCommand command => await h.Update.Handle(command, cancellationToken),
                DeleteTournamentScheduleEntryCommand command => await h.Delete.Handle(command, cancellationToken),
                _ => throw new NotSupportedException(request.GetType().Name),
            };
            return (TResponse)result;
        }

        public Task Send<TRequest>(TRequest request, CancellationToken cancellationToken = default)
            where TRequest : IRequest =>
            throw new NotSupportedException();

        public Task<object?> Send(object request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public IAsyncEnumerable<TResponse> CreateStream<TResponse>(IStreamRequest<TResponse> request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public IAsyncEnumerable<object?> CreateStream(object request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }
}

/// <summary>
/// Map-backed <see cref="ITournamentScheduleRepository"/>; <see cref="Writes"/> lists every accepted write. Like the
/// store, it does not filter entries by the draw: the draw store prunes them, and the handlers ignore stale ones.
/// </summary>
internal sealed class InMemoryTournamentScheduleRepository : ITournamentScheduleRepository
{
    private readonly Dictionary<Guid, List<CourtSlot>> _slots = [];
    private readonly Dictionary<Guid, Dictionary<string, ScheduledMatch>> _entries = [];

    public List<string> Writes { get; } = [];

    public void SeedEntry(Guid tournamentId, ScheduledMatch entry) => Entries(tournamentId)[entry.MatchId] = entry;

    public void SeedSlots(Guid tournamentId, params CourtSlot[] slots) => _slots[tournamentId] = [.. slots];

    public Task<IReadOnlyList<CourtSlot>> ListSlotsAsync(Guid tournamentId, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<CourtSlot>>((_slots.GetValueOrDefault(tournamentId) ?? [])
            .OrderBy(slot => slot.Date).ThenBy(slot => slot.Start).ThenBy(slot => slot.CourtId).ToList());

    public Task ReplaceSlotsAsync(Guid tournamentId, IReadOnlyList<CourtSlot> slots, CancellationToken cancellationToken = default)
    {
        Writes.Add("slots");
        _slots[tournamentId] = [.. slots];
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<ScheduledMatch>> ListEntriesAsync(Guid tournamentId, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<ScheduledMatch>>(Entries(tournamentId).Values
            .OrderBy(entry => entry.Date).ThenBy(entry => entry.Start).ThenBy(entry => entry.MatchId, StringComparer.Ordinal).ToList());

    public Task ReplaceEntriesAsync(Guid tournamentId, IReadOnlyList<ScheduledMatch> entries, CancellationToken cancellationToken = default)
    {
        Writes.Add("entries");
        _entries[tournamentId] = entries.ToDictionary(entry => entry.MatchId, StringComparer.Ordinal);
        return Task.CompletedTask;
    }

    public Task UpsertEntryAsync(Guid tournamentId, ScheduledMatch entry, CancellationToken cancellationToken = default)
    {
        Writes.Add($"entry:{entry.MatchId}");
        Entries(tournamentId)[entry.MatchId] = entry;
        return Task.CompletedTask;
    }

    public Task DeleteEntryAsync(Guid tournamentId, string matchId, CancellationToken cancellationToken = default)
    {
        Writes.Add($"delete:{matchId}");
        Entries(tournamentId).Remove(matchId);
        return Task.CompletedTask;
    }

    private Dictionary<string, ScheduledMatch> Entries(Guid tournamentId)
    {
        if (!_entries.TryGetValue(tournamentId, out var entries))
        {
            entries = new Dictionary<string, ScheduledMatch>(StringComparer.Ordinal);
            _entries[tournamentId] = entries;
        }

        return entries;
    }
}
