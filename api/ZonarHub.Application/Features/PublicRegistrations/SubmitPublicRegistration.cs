using MediatR;
using ZonarHub.Application.Abstractions;
using ZonarHub.Application.Features.EligibilityProfiles;
using ZonarHub.Application.Features.TournamentRegistrations;
using ZonarHub.Domain.Common;
using ZonarHub.Domain.Organizations;
using ZonarHub.Domain.Players;
using ZonarHub.Domain.Registrations;
using ZonarHub.Domain.Tournaments;

namespace ZonarHub.Application.Features.PublicRegistrations;

/// <summary>Registers a pair (or the modality's participants) of a showcase tournament anonymously (S2, S4, D4).</summary>
public sealed record SubmitPublicRegistrationCommand(string Slug, PublicRegistrationBody Body)
    : IRequest<Result<PublicRegistrationSubmittedResponse>>;

/// <remarks>
/// Order; nothing is written and the code stays usable until every check passed:
/// <list type="number">
/// <item>showcase tournament; open window (<see cref="PublicRegistrationErrors.Closed"/>); its slots
/// (<see cref="TournamentEligibilitySlots"/>);</item>
/// <item>contact email: with a <c>contactPlayerId</c>, that id must be one of the chosen participants' <c>playerId</c> and an
/// active, approved player of the organization with an email, whose stored email is used
/// (<see cref="PublicRegistrationErrors.ContactPlayerUnavailable"/>); otherwise <c>contactEmail</c>; participants (<see cref="RegistrationErrors.ParticipantsRequired"/>), each typed one valid as a new
/// <see cref="Player"/> with catalog references (<c>players.*</c>), no email or document repeated
/// (<see cref="RegistrationErrors.DuplicatePlayer"/>); a participant with a <c>playerId</c> (chosen from the player search)
/// skips these checks and its typed fields are ignored; the availability against the tournament dates
/// (<see cref="PublicRegistrationErrors.InvalidAvailability"/>);</item>
/// <item>the code of the contact email for this tournament (<see cref="PublicRegistrationErrors.InvalidCode"/>);</item>
/// <item>the typed slots: the <see cref="RegistrationRequest"/> rules (the same chosen player twice is
/// <see cref="RegistrationErrors.DuplicatePlayer"/>), then every filled slot exists and every required slot is filled
/// (<see cref="RegistrationErrors.InvalidSlot"/>, <see cref="RegistrationErrors.RequiredSlotMissing"/>);</item>
/// <item>each chosen participant is the organization's player with that id; each typed one is the organization's player with
/// its email, else with its document, else a new player. The lookups and the tournament's registrations are read on every
/// request, matched or not;</item>
/// <item>D3 eligibility of the new players' typed data with the tournament's category tolerance, with its specific errors;
/// missing data fails the rule that needs it (L8);</item>
/// <item>the stored players (L9): any refusal that depends on a stored player (email and document of two players, a
/// deactivated or rejected player, a chosen id that is not an active, approved player of the organization, one player in two
/// slots, a player in another active registration of the tournament, or its stored data failing D3) is the single
/// <see cref="PublicRegistrationErrors.ParticipantUnavailable"/>, whatever the cause. A typed participant may match a player
/// still pending approval.</item>
/// </list>
/// A stored player is reused as stored and never written from the public form (L9). Then the code is consumed, new players
/// are added pending the organizer's approval (<see cref="Player.CreatePendingApproval"/>) and the registration created as <c>pending</c> (the store makes it <c>waitlisted</c> when confirmed
/// plus pending reach the places), flagged for the organizer's gender review when a participant (typed or stored) with the
/// <c>unspecified</c> gender fills a female or male slot (<see cref="RegistrationEligibility.RequiresGenderReview"/>). A refusal of the store after the code was consumed returns its error; players written
/// before it remain (they are valid records).
/// </remarks>
public sealed class SubmitPublicRegistrationHandler
    : IRequestHandler<SubmitPublicRegistrationCommand, Result<PublicRegistrationSubmittedResponse>>
{
    private readonly PublicRegistrationScope _scope;
    private readonly ITournamentRegistrationRepository _registrations;
    private readonly IPlayerRepository _players;
    private readonly TournamentEligibilitySlots _slots;
    private readonly CatalogReferences _catalogs;
    private readonly PublicRegistrationCodes _codes;
    private readonly IClock _clock;

    public SubmitPublicRegistrationHandler(
        IPublicTournamentReadRepository showcase,
        ITournamentAdminRepository tournaments,
        ITournamentRegistrationRepository registrations,
        IPlayerRepository players,
        IEligibilityProfileRepository profiles,
        ITournamentModalityRepository modalities,
        IGenderRepository genders,
        ICategoryRepository categories,
        ICacheStore cache,
        IClock clock)
    {
        _scope = new PublicRegistrationScope(showcase, tournaments);
        _registrations = registrations;
        _players = players;
        _slots = new TournamentEligibilitySlots(profiles, modalities);
        _catalogs = new CatalogReferences(genders, categories);
        _codes = new PublicRegistrationCodes(cache, clock);
        _clock = clock;
    }

    public async Task<Result<PublicRegistrationSubmittedResponse>> Handle(SubmitPublicRegistrationCommand request, CancellationToken cancellationToken)
    {
        var loaded = await _scope.LoadAsync(request.Slug, cancellationToken);
        if (loaded.IsFailure)
            return Failure(loaded.Error);

        var tournament = loaded.Value;
        var now = _clock.UtcNow;
        if (PublicRegistrationScope.WindowState(tournament, now) != RegistrationWindowState.Open)
            return Failure(PublicRegistrationErrors.Closed);

        var slots = await _slots.ResolveAsync(tournament, cancellationToken);
        if (slots.IsFailure)
            return Failure(slots.Error);

        var body = request.Body;
        var organization = new OrganizationId(tournament.OrganizationId);
        if (body.ContactPlayerId is { } contactPlayer
            && !(body.Participants ?? []).Any(p => p is not null && p.PlayerId == contactPlayer))
            return Failure(PublicRegistrationErrors.ContactPlayerUnavailable);

        var email = await SendPublicRegistrationCodeHandler.ContactAsync(
            _players, organization, body.ContactPlayerId, body.ContactEmail, cancellationToken);
        if (email.IsFailure)
            return Failure(email.Error);

        var catalog = await _catalogs.LoadAsync(cancellationToken);
        var typed = Typed(body.Participants, organization, catalog, now);
        if (typed.IsFailure)
            return Failure(typed.Error);

        var availability = RegistrationAvailabilityContract.Parse(body.Availability, tournament);
        if (availability.IsFailure)
            return Failure(PublicRegistrationErrors.InvalidAvailability);

        // Held until the code is consumed or the submission is refused, so one code registers at most once.
        using var codeLock = await PublicRegistrationCodes.LockAsync(tournament.Id, email.Value, cancellationToken);
        if (!await _codes.VerifyAsync(tournament.Id, email.Value, body.Code, cancellationToken))
            return Failure(PublicRegistrationErrors.InvalidCode);

        var eligibility = catalog.ToEligibilityCatalog();
        var today = DateOnly.FromDateTime(now);
        var tolerance = tournament.CategoryTolerance;
        var shape = Request(tournament, email.Value, body.PublicNameConsent, typed.Value.Select(t => (t.SlotNumber, t.Chosen ?? t.Typed!.Id)));
        if (shape.IsFailure)
            return Failure(shape.Error);

        var unrestricted = slots.Value.Select(s => s with { GenderId = null, CategoryId = null, MinAge = null, MaxAge = null }).ToList();
        var filled = RegistrationEligibility.Check(
            unrestricted, typed.Value.Select(t => new EligibilityCandidate(t.SlotNumber, null, null, null)).ToList(), eligibility, today, tolerance);
        if (filled.IsFailure)
            return Failure(filled.Error);

        var matches = await MatchAsync(organization, typed.Value, cancellationToken);
        var registered = await _registrations.ListByTournamentAsync(tournament.Id, null, cancellationToken);

        var fresh = CheckSlots(slots.Value, matches.Where(m => m.IsNew).Select(m => Candidate(m.SlotNumber, m.Typed!)), eligibility, today, tolerance);
        if (fresh.IsFailure)
            return Failure(fresh.Error);

        if (!StoredCanRegister(matches, registered, slots.Value, eligibility, today, tolerance))
            return Failure(PublicRegistrationErrors.ParticipantUnavailable);

        // The shape passed and every player is distinct; this only guards the domain invariants.
        var built = Request(tournament, email.Value, body.PublicNameConsent, matches.Select(m => (m.SlotNumber, m.Registering.Id)));
        if (built.IsFailure)
            return Failure(built.Error);

        var registering = matches.Select(m => Candidate(m.SlotNumber, m.Registering)).ToList();
        var registration = (RegistrationEligibility.RequiresGenderReview(slots.Value, registering, eligibility)
            ? built.Value.ForGenderReview()
            : built.Value).WithAvailability(availability.Value);

        await _codes.ConsumeAsync(tournament.Id, email.Value, cancellationToken);
        foreach (var match in matches.Where(m => m.IsNew).OrderBy(m => m.SlotNumber))
        {
            var written = await PersistenceWrites.TryAsync(() => _players.AddAsync(match.Typed!, cancellationToken));
            if (written.IsFailure)
                return Failure(written.Error);
        }

        var created = await PersistenceWrites.TryAsync(() => _registrations.CreateAsync(registration, cancellationToken));
        if (created.IsFailure)
            return Failure(created.Error);

        var stored = created.Value.Registration;
        return Result.Success(new PublicRegistrationSubmittedResponse(
            stored.Id.Value.ToString(),
            RegistrationApiNames.Name(stored.Status),
            new PublicRegistrationPaymentResponse(
                RegistrationApiNames.Name(stored.PaymentStatus),
                stored.PaymentStatus == RegistrationPaymentStatus.NotRequired ? null : tournament.RegistrationFeePerPair)));
    }

    /// <summary>
    /// Each participant either chosen by id, or validated as a new player of the organization pending approval; no typed
    /// email or document twice.
    /// </summary>
    private static Result<IReadOnlyList<PublicEntry>> Typed(
        IReadOnlyList<PublicParticipantBody>? participants,
        OrganizationId organization,
        CatalogSnapshot catalog,
        DateTime now)
    {
        if (participants is null || participants.Count == 0 || participants.Any(p => p is null))
            return Result.Failure<IReadOnlyList<PublicEntry>>(RegistrationErrors.ParticipantsRequired);

        var entries = new List<PublicEntry>();
        foreach (var p in participants)
        {
            if (p.PlayerId is { } chosen)
            {
                entries.Add(new PublicEntry(p.SlotNumber, null, new PlayerId(chosen)));
                continue;
            }

            if (!catalog.HasGender(p.GenderId))
                return Result.Failure<IReadOnlyList<PublicEntry>>(PlayerErrors.UnknownGender);
            if (!catalog.AllowsPlayerGender(p.GenderId))
                return Result.Failure<IReadOnlyList<PublicEntry>>(PlayerErrors.GenderNotAllowed);
            if (!catalog.HasCategory(p.CategoryId))
                return Result.Failure<IReadOnlyList<PublicEntry>>(PlayerErrors.UnknownCategory);

            var player = Player.CreatePendingApproval(
                PlayerId.New(),
                organization,
                new PlayerDetails(p.FirstName!, p.LastName!, p.Email, p.Phone, p.DocumentId, p.BirthDate, p.GenderId, p.CategoryId, p.Club),
                now);
            if (player.IsFailure)
                return Result.Failure<IReadOnlyList<PublicEntry>>(player.Error);

            entries.Add(new PublicEntry(p.SlotNumber, player.Value, null));
        }

        var players = entries.Select(e => e.Typed).OfType<Player>().ToList();
        if (Repeats(players.Select(p => p.Email)) || Repeats(players.Select(p => p.DocumentId)))
            return Result.Failure<IReadOnlyList<PublicEntry>>(RegistrationErrors.DuplicatePlayer);

        return Result.Success<IReadOnlyList<PublicEntry>>(entries);

        static bool Repeats(IEnumerable<string?> values)
        {
            var present = values.OfType<string>().ToList();
            return present.Distinct(StringComparer.Ordinal).Count() != present.Count;
        }
    }

    /// <summary>
    /// The organization's player with each chosen id, and with each typed participant's email and with its document; every
    /// lookup always runs.
    /// </summary>
    private async Task<IReadOnlyList<ParticipantMatch>> MatchAsync(
        OrganizationId organization,
        IReadOnlyList<PublicEntry> entries,
        CancellationToken cancellationToken)
    {
        var matches = new List<ParticipantMatch>();
        foreach (var entry in entries)
        {
            if (entry.Chosen is { } chosen)
            {
                var stored = await _players.GetByIdAsync(organization, chosen, cancellationToken);
                matches.Add(new ParticipantMatch(entry.SlotNumber, null, null, null, true, stored));
                continue;
            }

            var input = entry.Typed!;
            var byEmail = input.Email is { } email ? await _players.FindByEmailAsync(organization, email, cancellationToken) : null;
            var byDocument = input.DocumentId is { } document ? await _players.FindByDocumentAsync(organization, document, cancellationToken) : null;
            matches.Add(new ParticipantMatch(entry.SlotNumber, input, byEmail, byDocument, false, null));
        }

        return matches;
    }

    /// <summary>
    /// True when every stored player may join as stored: a chosen id is an active, approved player of the organization, a
    /// typed match is one active player that is not rejected; one player per participant, in no other active registration of
    /// the tournament and eligible with its stored data. The caller never learns which rule failed (L9).
    /// </summary>
    private static bool StoredCanRegister(
        IReadOnlyList<ParticipantMatch> matches,
        IReadOnlyList<TournamentRegistrationDetails> registered,
        IReadOnlyList<EligibilitySlot> slots,
        EligibilityCatalog eligibility,
        DateOnly today,
        int tolerance)
    {
        var stored = matches.Where(m => !m.IsNew).ToList();
        if (stored.Any(m => m.Existing is null || m.IsConflict || !m.Existing.IsActive))
            return false;

        if (stored.Any(m => m.IsChosen ? m.Existing!.Status != PlayerStatus.Active : m.Existing!.Status == PlayerStatus.Rejected))
            return false;

        var ids = stored.Select(m => m.Existing!.Id).ToList();
        if (ids.Distinct().Count() != ids.Count)
            return false;

        if (registered.Any(d => d.Registration.IsActive && d.Registration.Participants.Any(p => ids.Contains(p.PlayerId))))
            return false;

        return CheckSlots(slots, stored.Select(m => Candidate(m.SlotNumber, m.Existing!)), eligibility, today, tolerance).IsSuccess;
    }

    /// <summary>D3 rules of only the given participants' slots (the filled and required slots are checked beforehand).</summary>
    private static Result CheckSlots(
        IReadOnlyList<EligibilitySlot> slots,
        IEnumerable<EligibilityCandidate> candidates,
        EligibilityCatalog eligibility,
        DateOnly today,
        int tolerance)
    {
        var subset = candidates.ToList();
        var numbers = subset.Select(c => c.SlotNumber).ToHashSet();
        return RegistrationEligibility.Check(slots.Where(s => numbers.Contains(s.SlotNumber)).ToList(), subset, eligibility, today, tolerance);
    }

    private static EligibilityCandidate Candidate(int slotNumber, Player player) =>
        new(slotNumber, player.GenderId, player.CategoryId, player.BirthDate);

    private static Result<RegistrationRequest> Request(
        TournamentAdminDto tournament,
        string contactEmail,
        bool publicNameConsent,
        IEnumerable<(int SlotNumber, PlayerId PlayerId)> participants) =>
        RegistrationRequest.Create(
            new TournamentId(tournament.Id),
            RegistrationSource.Public,
            RegistrationStatus.Pending,
            RegistrationRules.InitialPaymentStatus(tournament.RegistrationFeePerPair),
            contactEmail,
            null,
            publicNameConsent,
            participants.Select(p => new RegistrationParticipant(p.SlotNumber, p.PlayerId)).ToList());

    private static Result<PublicRegistrationSubmittedResponse> Failure(Error error) => Result.Failure<PublicRegistrationSubmittedResponse>(error);

    /// <summary>A participant of the body: a new player built from the typed data, or the id chosen from the player search.</summary>
    private sealed record PublicEntry(int SlotNumber, Player? Typed, PlayerId? Chosen);

    /// <summary>
    /// A participant and its stored player: the organization's player with the chosen id (<paramref name="IsChosen"/>), or
    /// the organization's players with the typed email and with the typed document.
    /// </summary>
    private sealed record ParticipantMatch(int SlotNumber, Player? Typed, Player? ByEmail, Player? ByDocument, bool IsChosen, Player? ChosenPlayer)
    {
        /// <summary>The stored player this participant is; null for a new player or a chosen id the organization lacks.</summary>
        public Player? Existing => IsChosen ? ChosenPlayer : ByEmail ?? ByDocument;

        /// <summary>A typed participant that matches no stored player: it becomes a new player.</summary>
        public bool IsNew => !IsChosen && Existing is null;

        /// <summary>The player the registration takes: the stored one, else the new one.</summary>
        public Player Registering => Existing ?? Typed!;

        /// <summary>The email and the document belong to two different players.</summary>
        public bool IsConflict => ByEmail is not null && ByDocument is not null && ByEmail.Id != ByDocument.Id;
    }
}
