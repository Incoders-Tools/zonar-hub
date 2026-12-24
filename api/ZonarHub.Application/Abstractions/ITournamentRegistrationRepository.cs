using ZonarHub.Domain.Players;
using ZonarHub.Domain.Registrations;
using ZonarHub.Domain.Teams;

namespace ZonarHub.Application.Abstractions;

/// <summary>
/// Store of tournament registrations and their participants (S4, D1, D2).
/// </summary>
/// <remarks>
/// Every write is one store call and one transaction that locks the tournament, re-applies the D2 rules
/// (<see cref="RegistrationRules"/>) against the current counts and, for existing registrations, checks the expected
/// <see cref="TournamentRegistrationVersion"/>. A refused write throws <see cref="PersistenceConflictException"/> with
/// one of the store errors of <see cref="RegistrationErrors.FromStoreCode"/> and writes nothing. Callers may validate
/// with the domain first for a precise error, but the store decision is the authoritative one (counts may have changed).
/// Reads do not filter by organization: the caller resolves the tournament and applies the tenant rule first.
/// </remarks>
public interface ITournamentRegistrationRepository
{
    /// <summary>
    /// The tournament's registrations ordered by creation time (then id), each with its participants and player summaries;
    /// only those in <paramref name="status"/> when given.
    /// </summary>
    Task<IReadOnlyList<TournamentRegistrationDetails>> ListByTournamentAsync(
        Guid tournamentId,
        RegistrationStatus? status = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// The organization's registrations (of any tournament) in <paramref name="statuses"/> that have the player as a
    /// participant, ordered by creation time (then id), each with its participants; none for an empty set of statuses.
    /// </summary>
    Task<IReadOnlyList<TournamentRegistrationDetails>> ListByPlayerAsync(
        Guid organizationId,
        PlayerId playerId,
        IReadOnlyCollection<RegistrationStatus> statuses,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// The organization's registrations (of any tournament) of the team in <paramref name="statuses"/>, ordered by creation
    /// time (then id), each with its participants; none for an empty set of statuses.
    /// </summary>
    Task<IReadOnlyList<TournamentRegistrationDetails>> ListByTeamAsync(
        Guid organizationId,
        TeamId teamId,
        IReadOnlyCollection<RegistrationStatus> statuses,
        CancellationToken cancellationToken = default);

    /// <summary>The tournament's registration with its participants, or null (also when it belongs to another tournament).</summary>
    Task<TournamentRegistrationDetails?> GetAsync(
        Guid tournamentId,
        TournamentRegistrationId id,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Creates the registration at revision 0 with the status <see cref="RegistrationRules.Admit"/> decides from the
    /// current counts (pending may become waitlisted), the request's gender review flag, its availability and its team. The organization is the tournament's.
    /// </summary>
    /// <exception cref="PersistenceConflictException">
    /// <see cref="RegistrationErrors.TournamentNotFound"/>, <see cref="RegistrationErrors.PlayerNotFound"/> (a player of
    /// another organization), <see cref="RegistrationErrors.TeamAlreadyRegistered"/> (the team has another active registration
    /// in the tournament), <see cref="RegistrationErrors.PlayerAlreadyRegistered"/>, <see cref="RegistrationErrors.CapacityReached"/>
    /// (confirmed request without a place).
    /// </exception>
    Task<TournamentRegistrationDetails> CreateAsync(RegistrationRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Moves the registration at <paramref name="expected"/> to <paramref name="status"/> at the next revision; a status
    /// other than confirmed clears its seed rank, and confirmed clears its gender review flag.
    /// </summary>
    /// <exception cref="PersistenceConflictException">
    /// <see cref="RegistrationErrors.ConcurrentModification"/> (not at <paramref name="expected"/> or deleted),
    /// <see cref="RegistrationErrors.InvalidTransition"/>, <see cref="RegistrationErrors.CapacityReached"/>.
    /// </exception>
    Task<TournamentRegistrationDetails> TransitionAsync(
        TournamentRegistrationVersion expected,
        RegistrationStatus status,
        CancellationToken cancellationToken = default);

    /// <summary>Sets the payment status of the registration at <paramref name="expected"/> at the next revision.</summary>
    /// <exception cref="PersistenceConflictException">
    /// <see cref="RegistrationErrors.ConcurrentModification"/> (not at <paramref name="expected"/> or deleted).
    /// </exception>
    Task<TournamentRegistrationDetails> SetPaymentStatusAsync(
        TournamentRegistrationVersion expected,
        RegistrationPaymentStatus paymentStatus,
        CancellationToken cancellationToken = default);

    /// <summary>Replaces the availability of the registration at <paramref name="expected"/> (null clears it) at the next revision.</summary>
    /// <exception cref="PersistenceConflictException">
    /// <see cref="RegistrationErrors.ConcurrentModification"/> (not at <paramref name="expected"/> or deleted).
    /// </exception>
    Task<TournamentRegistrationDetails> SetAvailabilityAsync(
        TournamentRegistrationVersion expected,
        RegistrationAvailability? availability,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Applies <paramref name="seeds"/> to the tournament's registrations with <see cref="RegistrationSeeding.Apply"/>
    /// against the current rows; every registration whose seed changes moves to its next revision. Registrations not
    /// listed keep their seed.
    /// </summary>
    /// <exception cref="PersistenceConflictException">
    /// The <see cref="RegistrationSeeding.Apply"/> refusal (<see cref="RegistrationErrors.NotFoundInTournament"/>,
    /// <see cref="RegistrationErrors.SeedNotConfirmed"/>, <see cref="RegistrationErrors.SeedOutOfRange"/>,
    /// <see cref="RegistrationErrors.SeedDuplicate"/>), or <see cref="RegistrationErrors.ConcurrentModification"/>.
    /// </exception>
    Task SetSeedRanksAsync(
        Guid tournamentId,
        IReadOnlyCollection<RegistrationSeed> seeds,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Number of the tournament's registrations in any of <paramref name="statuses"/> (all statuses when empty), e.g.
    /// confirmed and pending for a <see cref="RegistrationCapacity"/>.
    /// </summary>
    Task<int> CountAsync(
        Guid tournamentId,
        IReadOnlyCollection<RegistrationStatus> statuses,
        CancellationToken cancellationToken = default);
}

/// <summary>A stored registration at one revision: what a write expects to still be current.</summary>
public sealed record TournamentRegistrationVersion(TournamentRegistrationId RegistrationId, int Revision);

/// <summary>A registration with its participants' player summaries, ordered by slot.</summary>
/// <param name="Team">The registered team's summary; null for a registration of players (or a team deleted since).</param>
public sealed record TournamentRegistrationDetails(
    TournamentRegistration Registration,
    IReadOnlyList<RegisteredParticipant> Participants,
    RegisteredTeam? Team = null)
{
    /// <summary>The version a write of this registration expects.</summary>
    public TournamentRegistrationVersion Version => new(Registration.Id, Registration.Revision);
}

/// <summary>The team of a team registration as it is now.</summary>
/// <param name="MemberCount">The team's current number of members.</param>
public sealed record RegisteredTeam(TeamId Id, string Name, int MemberCount, TeamStatus Status);

/// <summary>A participant slot with the player data the admin lists, draw participants and eligibility checks use.</summary>
public sealed record RegisteredParticipant(
    int SlotNumber,
    PlayerId PlayerId,
    string FirstName,
    string LastName,
    string? Club,
    Guid? GenderId,
    Guid? CategoryId,
    DateOnly? BirthDate)
{
    /// <summary>First and last name separated by a space (as <see cref="Player.DisplayName"/>).</summary>
    public string DisplayName => $"{FirstName} {LastName}";
}
