using System.Data;
using Microsoft.EntityFrameworkCore;
using ZonarHub.Application.Abstractions;
using ZonarHub.Domain.Organizations;
using ZonarHub.Domain.Players;
using ZonarHub.Domain.Registrations;
using ZonarHub.Domain.Teams;
using ZonarHub.Domain.Tournaments;
using ZonarHub.Infrastructure.Persistence.Relational.Rows;

namespace ZonarHub.Infrastructure.Persistence.Relational.Repositories.Registrations;

/// <summary>
/// EF Core store of tournament registrations and their participants: the former SQL functions
/// <c>create_tournament_registration</c>, <c>transition_tournament_registration</c> and
/// <c>set_tournament_registration_payment_status</c> as C# inside one transaction each, plus the seed ranks
/// (<see cref="RegistrationSeeding"/>). Every write re-applies the D2
/// rules (<see cref="RegistrationRules"/>) against the current counts, checks the expected revision and bumps it, keeps
/// <c>is_active</c> and the participants' <c>active_tournament_id</c> in step with the status, and returns the registration
/// with its participants and player summaries (and its availability, <see cref="RegistrationAvailabilityDocuments"/>). A refusal throws <see cref="PersistenceConflictException"/> with the same
/// <see cref="RegistrationErrors"/> the functions raised and writes nothing. Enum columns use
/// <see cref="RegistrationWireNames"/>; timestamps come from <see cref="IClock"/>.
/// </summary>
/// <remarks>
/// Capacity race (portable, no row locks): create and transition run in a <see cref="IsolationLevel.Serializable"/>
/// transaction, so two writers that both counted the same places cannot both commit; the engine aborts one with a
/// serialization failure (<see cref="DatabaseErrorKind.SerializationFailure"/>). The aborted write is retried from the
/// start, at most <see cref="MaxAttempts"/> times, so it sees the winner's row and decides again (for example
/// <see cref="RegistrationErrors.CapacityReached"/>), as it would have behind the former tournament lock. When every
/// attempt is aborted, or the <c>revision</c> concurrency token no longer matches, the write is
/// <see cref="RegistrationErrors.ConcurrentModification"/>. The unique index on (<c>active_tournament_id</c>,
/// <c>player_id</c>) still guards one active registration per player and tournament for any writer; an engine that
/// reports that index instead of a serialization failure gives <see cref="RegistrationErrors.PlayerAlreadyRegistered"/>.
/// One active registration per team and tournament (<see cref="RegistrationErrors.TeamAlreadyRegistered"/>) is decided the
/// same way, inside the serializable create. Each registration of a team carries the team's current name, member count and
/// status (<see cref="RegisteredTeam"/>).
/// </remarks>
internal sealed class TournamentRegistrationRepository(
    ZonarHubDbContext context,
    IDatabaseErrorClassifier errors,
    IClock clock) : ITournamentRegistrationRepository
{
    /// <summary>Attempts of one write before a repeated serialization failure becomes a concurrent modification.</summary>
    internal const int MaxAttempts = 3;

    private const string ActivePlayerIndex = "ux_tournament_registration_participants_active_player";

    private static readonly string Confirmed = RegistrationStatus.Confirmed.ToWireName();
    private static readonly string Pending = RegistrationStatus.Pending.ToWireName();

    public async Task<IReadOnlyList<TournamentRegistrationDetails>> ListByTournamentAsync(
        Guid tournamentId,
        RegistrationStatus? status = null,
        CancellationToken cancellationToken = default)
    {
        var query = context.TournamentRegistrations.AsNoTracking().Where(r => r.TournamentId == tournamentId);
        if (status is { } value)
        {
            var wire = value.ToWireName();
            query = query.Where(r => r.Status == wire);
        }

        var rows = await query.OrderBy(r => r.CreatedAtUtc).ThenBy(r => r.Id).ToListAsync(cancellationToken);
        return await ToDetailsAsync(rows, cancellationToken);
    }

    public async Task<IReadOnlyList<TournamentRegistrationDetails>> ListByPlayerAsync(
        Guid organizationId,
        PlayerId playerId,
        IReadOnlyCollection<RegistrationStatus> statuses,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(statuses);
        if (statuses.Count == 0)
            return [];

        var wires = statuses.Distinct().Select(s => s.ToWireName()).ToList();
        var registrationIds = context.TournamentRegistrationParticipants.AsNoTracking()
            .Where(p => p.PlayerId == playerId.Value)
            .Select(p => p.RegistrationId);
        var rows = await context.TournamentRegistrations.AsNoTracking()
            .Where(r => r.OrganizationId == organizationId && wires.Contains(r.Status) && registrationIds.Contains(r.Id))
            .OrderBy(r => r.CreatedAtUtc).ThenBy(r => r.Id)
            .ToListAsync(cancellationToken);
        return await ToDetailsAsync(rows, cancellationToken);
    }

    public async Task<IReadOnlyList<TournamentRegistrationDetails>> ListByTeamAsync(
        Guid organizationId,
        TeamId teamId,
        IReadOnlyCollection<RegistrationStatus> statuses,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(statuses);
        if (statuses.Count == 0)
            return [];

        var wires = statuses.Distinct().Select(s => s.ToWireName()).ToList();
        var rows = await context.TournamentRegistrations.AsNoTracking()
            .Where(r => r.OrganizationId == organizationId && r.TeamId == teamId.Value && wires.Contains(r.Status))
            .OrderBy(r => r.CreatedAtUtc).ThenBy(r => r.Id)
            .ToListAsync(cancellationToken);
        return await ToDetailsAsync(rows, cancellationToken);
    }

    public async Task<TournamentRegistrationDetails?> GetAsync(
        Guid tournamentId,
        TournamentRegistrationId id,
        CancellationToken cancellationToken = default)
    {
        var rows = await context.TournamentRegistrations.AsNoTracking()
            .Where(r => r.Id == id.Value && r.TournamentId == tournamentId)
            .ToListAsync(cancellationToken);
        return (await ToDetailsAsync(rows, cancellationToken)).SingleOrDefault();
    }

    public async Task<TournamentRegistrationDetails> CreateAsync(RegistrationRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        RequireDefined(request.Source, nameof(request));
        RequireDefined(request.PaymentStatus, nameof(request));

        var id = Guid.NewGuid();
        var tournamentId = request.TournamentId.Value;
        await WriteAsync(IsolationLevel.Serializable, async () =>
        {
            var tournament = await context.Tournaments.AsNoTracking()
                .Where(t => t.Id == tournamentId)
                .Select(t => new { t.OrganizationId, t.MaxPairs })
                .FirstOrDefaultAsync(cancellationToken)
                ?? throw new PersistenceConflictException(RegistrationErrors.TournamentNotFound);

            var playerIds = request.Participants.Select(p => p.PlayerId.Value).ToList();
            var ownPlayers = await context.Players.AsNoTracking()
                .CountAsync(p => playerIds.Contains(p.Id) && p.OrganizationId == tournament.OrganizationId, cancellationToken);
            if (ownPlayers != playerIds.Count)
                throw new PersistenceConflictException(RegistrationErrors.PlayerNotFound);

            if (request.TeamId is { } team
                && await context.TournamentRegistrations.AsNoTracking()
                    .AnyAsync(r => r.TournamentId == tournamentId && r.TeamId == team.Value && r.IsActive, cancellationToken))
                throw new PersistenceConflictException(RegistrationErrors.TeamAlreadyRegistered);

            if (await context.TournamentRegistrationParticipants.AsNoTracking()
                    .AnyAsync(p => p.ActiveTournamentId == tournamentId && playerIds.Contains(p.PlayerId), cancellationToken))
                throw new PersistenceConflictException(RegistrationErrors.PlayerAlreadyRegistered);

            var capacity = new RegistrationCapacity(
                tournament.MaxPairs,
                await CountAsync(tournamentId, Confirmed, cancellationToken),
                await CountAsync(tournamentId, Pending, cancellationToken));
            var admitted = RegistrationRules.Admit(request.RequestedStatus, capacity);
            if (admitted.IsFailure)
                throw new PersistenceConflictException(admitted.Error);

            var nowUtc = Utc(clock.UtcNow);
            context.TournamentRegistrations.Add(new TournamentRegistrationRow
            {
                Id = id,
                TournamentId = tournamentId,
                OrganizationId = tournament.OrganizationId,
                Status = admitted.Value.ToWireName(),
                Source = request.Source.ToWireName(),
                PaymentStatus = request.PaymentStatus.ToWireName(),
                ContactEmail = request.ContactEmail,
                Notes = request.Notes,
                PublicNameConsent = request.PublicNameConsent,
                RequiresGenderReview = request.RequiresGenderReview,
                Availability = RegistrationAvailabilityDocuments.ToDocument(request.Availability),
                TeamId = request.TeamId?.Value,
                IsActive = RegistrationRules.IsActive(admitted.Value),
                Revision = 0,
                CreatedAtUtc = nowUtc,
                UpdatedAtUtc = nowUtc,
            });
            context.TournamentRegistrationParticipants.AddRange(request.Participants.Select(p => new TournamentRegistrationParticipantRow
            {
                RegistrationId = id,
                SlotNumber = p.SlotNumber,
                TournamentId = tournamentId,
                ActiveTournamentId = tournamentId,
                PlayerId = p.PlayerId.Value,
            }));
            await context.SaveChangesAsync(cancellationToken);
        }, cancellationToken);

        return await DocumentAsync(id, cancellationToken);
    }

    public async Task<TournamentRegistrationDetails> TransitionAsync(
        TournamentRegistrationVersion expected,
        RegistrationStatus status,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(expected);
        RequireDefined(status, nameof(status));

        await WriteAsync(IsolationLevel.Serializable, async () =>
        {
            var row = await ExpectedAsync(expected, cancellationToken);
            var from = Parse<RegistrationStatus>(row.Status, "status", RegistrationWireNames.TryParse);

            // Only a confirmation reads the places; the default capacity (no limit) never refuses the other moves.
            var capacity = status == RegistrationStatus.Confirmed
                ? new RegistrationCapacity(
                    await context.Tournaments.AsNoTracking()
                        .Where(t => t.Id == row.TournamentId)
                        .Select(t => t.MaxPairs)
                        .FirstOrDefaultAsync(cancellationToken),
                    await CountAsync(row.TournamentId, Confirmed, cancellationToken),
                    0)
                : default;
            var allowed = RegistrationRules.CheckTransition(from, status, capacity);
            if (allowed.IsFailure)
                throw new PersistenceConflictException(allowed.Error);

            // Every allowed move starts from an active status (rejected and cancelled are final), so a move to a final
            // status is the only one that changes the active flags: it frees the participants' players.
            var isActive = RegistrationRules.IsActive(status);
            if (!isActive)
            {
                var participants = await context.TournamentRegistrationParticipants
                    .Where(p => p.RegistrationId == row.Id)
                    .ToListAsync(cancellationToken);
                foreach (var participant in participants)
                    participant.ActiveTournamentId = null;
            }

            row.Status = status.ToWireName();
            row.IsActive = isActive;
            if (status != RegistrationStatus.Confirmed)
                row.SeedRank = null;
            else
                row.RequiresGenderReview = false;
            Touch(row);
            await context.SaveChangesAsync(cancellationToken);
        }, cancellationToken);

        return await DocumentAsync(expected.RegistrationId.Value, cancellationToken);
    }

    public async Task<TournamentRegistrationDetails> SetPaymentStatusAsync(
        TournamentRegistrationVersion expected,
        RegistrationPaymentStatus paymentStatus,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(expected);
        RequireDefined(paymentStatus, nameof(paymentStatus));

        // No count is read, so the revision token alone serializes payment writes.
        await WriteAsync(IsolationLevel.ReadCommitted, async () =>
        {
            var row = await ExpectedAsync(expected, cancellationToken);
            row.PaymentStatus = paymentStatus.ToWireName();
            Touch(row);
            await context.SaveChangesAsync(cancellationToken);
        }, cancellationToken);

        return await DocumentAsync(expected.RegistrationId.Value, cancellationToken);
    }

    public async Task<TournamentRegistrationDetails> SetAvailabilityAsync(
        TournamentRegistrationVersion expected,
        RegistrationAvailability? availability,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(expected);

        // Like the payment: no count is read, so the revision token alone serializes availability writes.
        await WriteAsync(IsolationLevel.ReadCommitted, async () =>
        {
            var row = await ExpectedAsync(expected, cancellationToken);
            row.Availability = RegistrationAvailabilityDocuments.ToDocument(availability);
            Touch(row);
            await context.SaveChangesAsync(cancellationToken);
        }, cancellationToken);

        return await DocumentAsync(expected.RegistrationId.Value, cancellationToken);
    }

    public async Task SetSeedRanksAsync(
        Guid tournamentId,
        IReadOnlyCollection<RegistrationSeed> seeds,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(seeds);

        // Serializable like the transitions: a status change committed meanwhile aborts one of the two writes, and the
        // retry applies the seed rules to the winner's rows.
        await WriteAsync(IsolationLevel.Serializable, async () =>
        {
            var rows = await context.TournamentRegistrations.Where(r => r.TournamentId == tournamentId).ToListAsync(cancellationToken);
            var changes = RegistrationSeeding.Apply(
                rows.Select(r => new RegistrationSeedState(
                    new TournamentRegistrationId(r.Id), Parse<RegistrationStatus>(r.Status, "status", RegistrationWireNames.TryParse), r.SeedRank))
                    .ToList(),
                seeds);
            if (changes.IsFailure)
                throw new PersistenceConflictException(changes.Error);

            foreach (var row in rows.Where(r => changes.Value.ContainsKey(new TournamentRegistrationId(r.Id))))
            {
                row.SeedRank = changes.Value[new TournamentRegistrationId(row.Id)];
                Touch(row);
            }

            await context.SaveChangesAsync(cancellationToken);
        }, cancellationToken);
    }

    public async Task<int> CountAsync(
        Guid tournamentId,
        IReadOnlyCollection<RegistrationStatus> statuses,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(statuses);

        var query = context.TournamentRegistrations.AsNoTracking().Where(r => r.TournamentId == tournamentId);
        if (statuses.Count > 0)
        {
            var wires = statuses.Distinct().Select(s => s.ToWireName()).ToList();
            query = query.Where(r => wires.Contains(r.Status));
        }

        return await query.CountAsync(cancellationToken);
    }

    /// <summary>
    /// Runs <paramref name="write"/> in one transaction at <paramref name="isolation"/>, retrying it from the start after a
    /// serialization failure (see the class remarks), and maps store refusals to <see cref="PersistenceConflictException"/>.
    /// No registration row stays tracked afterwards.
    /// </summary>
    private async Task WriteAsync(IsolationLevel isolation, Func<Task> write, CancellationToken cancellationToken)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                await using (var transaction = await context.Database.BeginTransactionAsync(isolation, cancellationToken))
                {
                    await write();
                    await transaction.CommitAsync(cancellationToken);
                }

                return;
            }
            catch (Exception exception) when (errors.Classify(exception).Kind == DatabaseErrorKind.SerializationFailure)
            {
                if (attempt == MaxAttempts)
                    throw new PersistenceConflictException(RegistrationErrors.ConcurrentModification);
            }
            catch (DbUpdateConcurrencyException)
            {
                throw new PersistenceConflictException(RegistrationErrors.ConcurrentModification);
            }
            catch (DbUpdateException exception) when (errors.Classify(exception) is
                { Kind: DatabaseErrorKind.UniqueViolation, ConstraintName: ActivePlayerIndex })
            {
                throw new PersistenceConflictException(RegistrationErrors.PlayerAlreadyRegistered);
            }
            finally
            {
                context.DetachAll<TournamentRegistrationRow>();
                context.DetachAll<TournamentRegistrationParticipantRow>();
            }
        }
    }

    /// <summary>The tracked registration at the expected revision; a missing or newer one is a concurrent modification.</summary>
    private async Task<TournamentRegistrationRow> ExpectedAsync(TournamentRegistrationVersion expected, CancellationToken cancellationToken)
    {
        var row = await context.TournamentRegistrations.FirstOrDefaultAsync(r => r.Id == expected.RegistrationId.Value, cancellationToken);
        return row is not null && row.Revision == expected.Revision
            ? row
            : throw new PersistenceConflictException(RegistrationErrors.ConcurrentModification);
    }

    private void Touch(TournamentRegistrationRow row)
    {
        row.Revision++;
        row.UpdatedAtUtc = Utc(clock.UtcNow);
    }

    private Task<int> CountAsync(Guid tournamentId, string status, CancellationToken cancellationToken) =>
        context.TournamentRegistrations.AsNoTracking().CountAsync(r => r.TournamentId == tournamentId && r.Status == status, cancellationToken);

    private async Task<TournamentRegistrationDetails> DocumentAsync(Guid id, CancellationToken cancellationToken)
    {
        var rows = await context.TournamentRegistrations.AsNoTracking().Where(r => r.Id == id).ToListAsync(cancellationToken);
        return (await ToDetailsAsync(rows, cancellationToken)).Single();
    }

    /// <summary>The registrations in their order, each with its participants by slot and their player summaries.</summary>
    private async Task<IReadOnlyList<TournamentRegistrationDetails>> ToDetailsAsync(
        List<TournamentRegistrationRow> rows,
        CancellationToken cancellationToken)
    {
        if (rows.Count == 0)
            return [];

        var ids = rows.Select(r => r.Id).ToList();
        var participants = (await context.TournamentRegistrationParticipants.AsNoTracking()
                .Where(p => ids.Contains(p.RegistrationId))
                .Join(
                    context.Players.AsNoTracking(),
                    p => p.PlayerId,
                    player => player.Id,
                    (p, player) => new
                    {
                        p.RegistrationId,
                        Summary = new RegisteredParticipant(
                            p.SlotNumber,
                            new PlayerId(player.Id),
                            player.FirstName,
                            player.LastName,
                            player.Club,
                            player.GenderId,
                            player.CategoryId,
                            player.BirthDate),
                    })
                .ToListAsync(cancellationToken))
            .ToLookup(p => p.RegistrationId, p => p.Summary);
        var teams = await TeamsAsync(rows, cancellationToken);

        return rows.Select(row => ToDetails(
                row,
                participants[row.Id].OrderBy(p => p.SlotNumber).ToList(),
                row.TeamId is { } team ? teams.GetValueOrDefault(team) : null))
            .ToList();
    }

    /// <summary>The current summary of every team the registrations reference, by id; a deleted team is missing.</summary>
    private async Task<Dictionary<Guid, RegisteredTeam>> TeamsAsync(List<TournamentRegistrationRow> rows, CancellationToken cancellationToken)
    {
        var ids = rows.Where(r => r.TeamId is not null).Select(r => r.TeamId!.Value).Distinct().ToList();
        if (ids.Count == 0)
            return [];

        var teams = await context.Teams.AsNoTracking()
            .Where(t => ids.Contains(t.Id))
            .Select(t => new { t.Id, t.Name, t.Status, Members = context.TeamMembers.Count(m => m.TeamId == t.Id) })
            .ToListAsync(cancellationToken);
        return teams.ToDictionary(
            t => t.Id,
            t => new RegisteredTeam(new TeamId(t.Id), t.Name, t.Members, TeamWireNames.Parse(t.Status)));
    }

    private static TournamentRegistrationDetails ToDetails(
        TournamentRegistrationRow row,
        List<RegisteredParticipant> participants,
        RegisteredTeam? team) => new(
        TournamentRegistration.Reconstitute(
            new TournamentRegistrationId(row.Id),
            new TournamentId(row.TournamentId),
            new OrganizationId(row.OrganizationId),
            Parse<RegistrationStatus>(row.Status, "status", RegistrationWireNames.TryParse),
            Parse<RegistrationSource>(row.Source, "source", RegistrationWireNames.TryParse),
            Parse<RegistrationPaymentStatus>(row.PaymentStatus, "payment_status", RegistrationWireNames.TryParse),
            row.ContactEmail,
            row.Notes,
            row.PublicNameConsent,
            participants.Select(p => new RegistrationParticipant(p.SlotNumber, p.PlayerId)).ToList(),
            row.Revision,
            Utc(row.CreatedAtUtc),
            Utc(row.UpdatedAtUtc),
            row.SeedRank,
            row.RequiresGenderReview,
            RegistrationAvailabilityDocuments.ToDomain(row.Availability),
            row.TeamId is { } teamId ? new TeamId(teamId) : null),
        participants,
        team);

    private static DateTime Utc(DateTime value) => DateTime.SpecifyKind(value, DateTimeKind.Utc);

    private static void RequireDefined<TEnum>(TEnum value, string parameter)
        where TEnum : struct, Enum
    {
        if (!Enum.IsDefined(value))
            throw new ArgumentOutOfRangeException(parameter, value, $"Unknown {typeof(TEnum).Name}.");
    }

    private delegate bool Parser<T>(string? name, out T value);

    private static T Parse<T>(string value, string column, Parser<T> parse) =>
        parse(value, out var parsed) ? parsed : throw new InvalidOperationException($"Unknown stored {column} '{value}'.");
}
