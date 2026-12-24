using MediatR;
using ZonarHub.Application.Abstractions;
using ZonarHub.Application.Features.AdminTournaments;
using ZonarHub.Application.Features.EligibilityProfiles;
using ZonarHub.Application.Features.Players;
using ZonarHub.Application.Features.TournamentDraws;
using ZonarHub.Domain.Common;
using ZonarHub.Domain.Organizations;
using ZonarHub.Domain.Players;
using ZonarHub.Domain.Registrations;
using ZonarHub.Domain.Teams;
using ZonarHub.Domain.Tournaments;
using ZonarHub.Domain.Users;

namespace ZonarHub.Application.Features.TournamentRegistrations;

/// <summary>
/// Registers players of the tournament's organization from the backoffice (S4, D5); in a teams tournament, one of its teams
/// (S1, S3, S4 of teams).
/// </summary>
public sealed record CreateTournamentRegistrationCommand(Guid TournamentId, CreateRegistrationBody Body)
    : IRequest<Result<TournamentRegistrationResponse>>;

/// <remarks>
/// Order, nothing written before the store call: tenant rule; requested status (<see cref="RegistrationErrors.InvalidStatus"/>
/// unless pending or confirmed); the team (<see cref="RegistrationErrors.TeamRequired"/> without <c>teamId</c> in a teams
/// tournament, <see cref="RegistrationErrors.TeamNotAllowed"/> with one in any other; <see cref="CheckTeam"/>), whose members
/// in order become the participants; the <see cref="RegistrationRequest"/> rules; the availability
/// (<see cref="RegistrationErrors.InvalidAvailability"/>, against the tournament dates); every player an active player of the
/// organization that is not rejected (<see cref="RegistrationErrors.PlayerNotFound"/>; a player pending approval may be
/// picked); D3 eligibility (<see cref="RegistrationEligibility"/>) with the tournament's category tolerance against the slots
/// of <see cref="TournamentEligibilitySlots"/> (the active profile, else the tournament's own rules). A
/// player with the <c>unspecified</c> gender in a female or male slot passes D3 but holds the registration pending and
/// flagged for review (<see cref="RegistrationRequest.ForGenderReview"/>), even when <c>confirmed</c> was requested. The store then decides the status
/// (pending may become waitlisted) and refuses <see cref="RegistrationErrors.TeamAlreadyRegistered"/>,
/// <see cref="RegistrationErrors.PlayerAlreadyRegistered"/> (<see cref="RegistrationErrors.MemberAlreadyRegistered"/> for a
/// team) and <see cref="RegistrationErrors.CapacityReached"/>. A team pending approval keeps its registration pending even
/// when <c>confirmed</c> was requested. The payment status starts pending when the tournament has a fee. A registration
/// stored as confirmed approves its players pending approval (<see cref="PendingPlayerApprovals"/>).
/// </remarks>
public sealed class CreateTournamentRegistrationHandler
    : IRequestHandler<CreateTournamentRegistrationCommand, Result<TournamentRegistrationResponse>>
{
    private readonly TournamentDrawScope _scope;
    private readonly ITournamentRegistrationRepository _registrations;
    private readonly IPlayerRepository _players;
    private readonly ITeamRepository _teams;
    private readonly ITournamentModalityRepository _modalities;
    private readonly TournamentEligibilitySlots _slots;
    private readonly CatalogReferences _catalogs;
    private readonly IClock _clock;

    public CreateTournamentRegistrationHandler(
        ICurrentUser currentUser,
        IUserRepository users,
        IOrganizationRepository organizations,
        ITournamentAdminRepository tournaments,
        ITournamentRegistrationRepository registrations,
        IPlayerRepository players,
        ITeamRepository teams,
        IEligibilityProfileRepository profiles,
        ITournamentModalityRepository modalities,
        IGenderRepository genders,
        ICategoryRepository categories,
        IClock clock)
    {
        _scope = new TournamentDrawScope(currentUser, users, organizations, tournaments);
        _registrations = registrations;
        _players = players;
        _teams = teams;
        _modalities = modalities;
        _slots = new TournamentEligibilitySlots(profiles, modalities);
        _catalogs = new CatalogReferences(genders, categories);
        _clock = clock;
    }

    public async Task<Result<TournamentRegistrationResponse>> Handle(
        CreateTournamentRegistrationCommand request,
        CancellationToken cancellationToken)
    {
        var loaded = await _scope.LoadTournamentAsync(request.TournamentId, cancellationToken);
        if (loaded.IsFailure)
            return Failure(loaded.Error);

        var tournament = loaded.Value;
        var body = request.Body;
        var status = body.Status ?? RegistrationApiNames.Name(RegistrationStatus.Pending);
        if (!RegistrationApiNames.TryParse(status, out RegistrationStatus requested)
            || requested is not (RegistrationStatus.Pending or RegistrationStatus.Confirmed))
            return Failure(RegistrationErrors.InvalidStatus);

        var team = await TeamAsync(tournament, body.TeamId, cancellationToken);
        if (team.IsFailure)
            return Failure(team.Error);

        var participants = team.Value is { } registering
            ? registering.Members.Select((id, index) => new RegistrationParticipant(index + 1, id)).ToList()
            : (body.Participants ?? []).Select(p => new RegistrationParticipant(p.SlotNumber, new PlayerId(p.PlayerId))).ToList();
        var built = RegistrationRequest.Create(
            new TournamentId(tournament.Id),
            RegistrationSource.Admin,
            requested,
            RegistrationRules.InitialPaymentStatus(tournament.RegistrationFeePerPair),
            body.ContactEmail,
            body.Notes,
            body.PublicNameConsent,
            participants,
            team.Value?.Id);
        if (built.IsFailure)
            return Failure(built.Error);

        var availability = RegistrationAvailabilityContract.Parse(body.Availability, tournament);
        if (availability.IsFailure)
            return Failure(availability.Error);

        var registration = built.Value.WithAvailability(availability.Value);
        if (team.Value is { Status: TeamStatus.PendingApproval })
            registration = registration.HeldPending();

        var organization = new OrganizationId(tournament.OrganizationId);
        var players = (await _players.GetByIdsAsync(organization, registration.Participants.Select(p => p.PlayerId).ToList(), cancellationToken))
            .Where(p => p.IsActive && p.Status != PlayerStatus.Rejected)
            .ToDictionary(p => p.Id);
        if (registration.Participants.Any(p => !players.ContainsKey(p.PlayerId)))
            return Failure(RegistrationErrors.PlayerNotFound);

        var slots = await _slots.ResolveAsync(tournament, cancellationToken);
        if (slots.IsFailure)
            return Failure(slots.Error);

        var catalog = (await _catalogs.LoadAsync(cancellationToken)).ToEligibilityCatalog();
        var candidates = registration.Participants.Select(p =>
        {
            var player = players[p.PlayerId];
            return new EligibilityCandidate(p.SlotNumber, player.GenderId, player.CategoryId, player.BirthDate);
        }).ToList();
        var eligible = RegistrationEligibility.Check(
            slots.Value, candidates, catalog, DateOnly.FromDateTime(_clock.UtcNow), tournament.CategoryTolerance);
        if (eligible.IsFailure)
            return Failure(eligible.Error);

        if (RegistrationEligibility.RequiresGenderReview(slots.Value, candidates, catalog))
            registration = registration.ForGenderReview();

        var created = await PersistenceWrites.TryAsync(() => _registrations.CreateAsync(registration, cancellationToken));
        if (created.IsFailure)
            return Failure(team.Value is not null && created.Error == RegistrationErrors.PlayerAlreadyRegistered
                ? RegistrationErrors.MemberAlreadyRegistered
                : created.Error);

        if (created.Value.Registration.Status == RegistrationStatus.Confirmed)
            await PendingPlayerApprovals.ApproveAsync(_players, organization, players.Keys, _clock.UtcNow, cancellationToken);

        return Result.Success(TournamentRegistrationMapper.ToResponse(created.Value));
    }

    /// <summary>
    /// The team the request registers: null in a tournament of another modality without <c>teamId</c>; otherwise the team
    /// rules of the remarks.
    /// </summary>
    private async Task<Result<Team?>> TeamAsync(TournamentAdminDto tournament, Guid? teamId, CancellationToken cancellationToken)
    {
        var isTeams = await TeamsModality.IsTeamsAsync(_modalities, tournament.ModalityId, cancellationToken);
        if (isTeams != teamId.HasValue)
            return Result.Failure<Team?>(isTeams ? RegistrationErrors.TeamRequired : RegistrationErrors.TeamNotAllowed);

        if (teamId is not { } id)
            return Result.Success<Team?>(null);

        return CheckTeam(tournament, await _teams.GetByIdAsync(new OrganizationId(tournament.OrganizationId), new TeamId(id), cancellationToken));
    }

    /// <summary>
    /// <see cref="RegistrationErrors.TeamNotFound"/> unless <paramref name="team"/> is an active, not rejected team of the
    /// tournament's sport (the caller reads it under the tournament's organization), then
    /// <see cref="RegistrationErrors.TeamSizeOutOfRange"/> when its member count is outside the tournament's team size.
    /// Shared with the public registration.
    /// </summary>
    internal static Result<Team?> CheckTeam(TournamentAdminDto tournament, Team? team)
    {
        if (team is null || !team.IsActive || team.Status == TeamStatus.Rejected || team.SportId.Value != tournament.SportId)
            return Result.Failure<Team?>(RegistrationErrors.TeamNotFound);

        return TeamSize.Allows(tournament.TeamMinMembers, tournament.TeamMaxMembers, team.Members.Count)
            ? Result.Success<Team?>(team)
            : Result.Failure<Team?>(RegistrationErrors.TeamSizeOutOfRange);
    }

    private static Result<TournamentRegistrationResponse> Failure(Error error) =>
        Result.Failure<TournamentRegistrationResponse>(error);
}
