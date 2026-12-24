using MediatR;
using ZonarHub.Application.Abstractions;
using ZonarHub.Application.Common.Pagination;
using ZonarHub.Application.Common.Text;
using ZonarHub.Application.Features.AdminTournaments.Create;
using ZonarHub.Application.Features.AdminTournaments.GetById;
using ZonarHub.Application.Features.AdminTournaments.Update;
using ZonarHub.Application.Features.EligibilityProfiles;
using ZonarHub.Application.Features.Players;
using ZonarHub.Application.Features.Teams;
using ZonarHub.Application.Features.TournamentRegistrations;
using ZonarHub.Domain.Organizations;
using ZonarHub.Domain.Players;
using ZonarHub.Domain.Registrations;
using ZonarHub.Domain.Sports;
using ZonarHub.Domain.Teams;
using ZonarHub.Domain.Tournaments;
using ZonarHub.Domain.Users;
using ZonarHub.Infrastructure.Persistence.InMemory;
using ZonarHub.Tests.Application.AdminTournaments;
using ZonarHub.Tests.Application.PublicTournaments;

namespace ZonarHub.Tests.Application.Registrations;

/// <summary>
/// Wires the real player, eligibility profile and registration handlers to the in-memory user/organization stores, the
/// recording tournament repository and in-memory stores that model the R1 store rules.
/// </summary>
internal sealed class RegistrationsTestHarness
{
    public static readonly DateTime Now = new(2026, 11, 11, 12, 0, 0, DateTimeKind.Utc);

    public static readonly Guid Male = Guid.Parse("a1000000-0000-0000-0000-000000000001");
    public static readonly Guid Female = Guid.Parse("a1000000-0000-0000-0000-000000000002");
    public static readonly Guid Mixed = Guid.Parse("a1000000-0000-0000-0000-000000000003");
    public static readonly Guid Unspecified = Guid.Parse("a1000000-0000-0000-0000-000000000004");
    public static readonly Guid Third = Guid.Parse("b1000000-0000-0000-0000-000000000003");
    public static readonly Guid Fourth = Guid.Parse("b1000000-0000-0000-0000-000000000004");
    public static readonly Guid Sixth = Guid.Parse("b1000000-0000-0000-0000-000000000006");
    public static readonly Guid SingleModality = Guid.Parse("550e8400-e29b-41d4-a716-446655440001");
    public static readonly Guid DoublesModality = Guid.Parse("550e8400-e29b-41d4-a716-446655440002");
    public static readonly Guid TeamsModality = Guid.Parse("550e8400-e29b-41d4-a716-446655440003");
    public static readonly Guid Futbol = Guid.Parse("293aabec-31db-4f5a-9e22-8eb218f4d11a");
    public static readonly Guid Rugby = Guid.Parse("725d42b7-2298-4f55-acf4-4ab99f910fd2");

    public RegistrationsTestHarness()
    {
        Tournaments = new AdminTournamentsListTestHarness(Now);
        Players = new InMemoryPlayerRepository();
        Teams = new InMemoryTeamRepository();
        Profiles = new InMemoryEligibilityProfileRepository(Tournaments.Tournaments);
        Registrations = new InMemoryTournamentRegistrationRepository(Players, Tournaments.Tournaments, Now, Teams);
        OrganizationSports = new InMemoryOrganizationSportRepository(new InMemoryOrganizationSportStore());
        Categories.Items.AddRange([Category(Third, 3), Category(Fourth, 4), Category(Sixth, 6)]);
        Modalities.Items.AddRange(
        [
            new(SingleModality, "Individual", "Single", "Individual", "single", 1, true),
            new(DoublesModality, "Parejas", "Doubles", "Duplas", "doubles", 2, true),
            new(TeamsModality, "Equipos", "Teams", "Equipes", "teams", 3, true),
        ]);

        var u = Tournaments.Users;
        SearchPlayers = new SearchPlayersHandler(u.CurrentUser, u.Users, u.Organizations, Players);
        GetPlayer = new GetPlayerHandler(u.CurrentUser, u.Users, u.Organizations, Players);
        CreatePlayer = new CreatePlayerHandler(u.CurrentUser, u.Users, u.Organizations, Players, Genders, Categories, u.Clock);
        UpdatePlayer = new UpdatePlayerHandler(u.CurrentUser, u.Users, u.Organizations, Players, Genders, Categories, u.Clock);
        ApprovePlayer = new ApprovePlayerHandler(u.CurrentUser, u.Users, u.Organizations, Players, u.Clock);
        RejectPlayer = new RejectPlayerHandler(u.CurrentUser, u.Users, u.Organizations, Players, Registrations, u.Clock);
        ListProfiles = new ListEligibilityProfilesHandler(u.CurrentUser, u.Users, u.Organizations, Profiles);
        GetProfile = new GetEligibilityProfileHandler(u.CurrentUser, u.Users, u.Organizations, Profiles);
        CreateProfile = new CreateEligibilityProfileHandler(u.CurrentUser, u.Users, u.Organizations, Profiles, Genders, Categories, u.Clock);
        UpdateProfile = new UpdateEligibilityProfileHandler(u.CurrentUser, u.Users, u.Organizations, Profiles, Genders, Categories, u.Clock);
        DeleteProfile = new DeleteEligibilityProfileHandler(u.CurrentUser, u.Users, u.Organizations, Profiles);
        GetTournamentProfile = new GetTournamentEligibilityProfileHandler(u.CurrentUser, u.Users, u.Organizations, Tournaments.Tournaments, Profiles);
        SetTournamentProfile = new SetTournamentEligibilityProfileHandler(u.CurrentUser, u.Users, u.Organizations, Tournaments.Tournaments, Profiles);
        ListRegistrations = new ListTournamentRegistrationsHandler(u.CurrentUser, u.Users, u.Organizations, Tournaments.Tournaments, Registrations);
        GetRegistration = new GetTournamentRegistrationHandler(u.CurrentUser, u.Users, u.Organizations, Tournaments.Tournaments, Registrations);
        CreateRegistration = new CreateTournamentRegistrationHandler(
            u.CurrentUser, u.Users, u.Organizations, Tournaments.Tournaments, Registrations, Players, Teams, Profiles, Modalities, Genders, Categories, u.Clock);
        Transition = new TransitionTournamentRegistrationHandler(
            u.CurrentUser, u.Users, u.Organizations, Tournaments.Tournaments, Registrations, Players, Teams, u.Clock);
        Payment = new SetTournamentRegistrationPaymentHandler(u.CurrentUser, u.Users, u.Organizations, Tournaments.Tournaments, Registrations);
        SetAvailability = new SetTournamentRegistrationAvailabilityHandler(u.CurrentUser, u.Users, u.Organizations, Tournaments.Tournaments, Registrations);
        DrawParticipants = new ListRegistrationDrawParticipantsHandler(u.CurrentUser, u.Users, u.Organizations, Tournaments.Tournaments, Registrations);
        SetClosed = new SetTournamentRegistrationsClosedHandler(u.CurrentUser, u.Users, u.Organizations, Tournaments.Tournaments, u.Clock);
        SetSeeds = new SetTournamentRegistrationSeedsHandler(u.CurrentUser, u.Users, u.Organizations, Tournaments.Tournaments, Registrations);
        SearchTeams = new SearchTeamsHandler(u.CurrentUser, u.Users, u.Organizations, Teams, Players);
        GetTeam = new GetTeamHandler(u.CurrentUser, u.Users, u.Organizations, Teams, Players);
        CreateTeam = new CreateTeamHandler(u.CurrentUser, u.Users, u.Organizations, Teams, Players, OrganizationSports, Categories, u.Clock);
        UpdateTeam = new UpdateTeamHandler(u.CurrentUser, u.Users, u.Organizations, Teams, Players, OrganizationSports, Categories, u.Clock);
        DeleteTeam = new DeleteTeamHandler(u.CurrentUser, u.Users, u.Organizations, Teams);
        ApproveTeam = new ApproveTeamHandler(u.CurrentUser, u.Users, u.Organizations, Teams, u.Clock);
        RejectTeam = new RejectTeamHandler(u.CurrentUser, u.Users, u.Organizations, Teams, Registrations, u.Clock);
        Sender = new HandlerSender(this);
    }

    public AdminTournamentsListTestHarness Tournaments { get; }
    public InMemoryPlayerRepository Players { get; }
    public InMemoryTeamRepository Teams { get; }
    public InMemoryOrganizationSportRepository OrganizationSports { get; }
    public InMemoryEligibilityProfileRepository Profiles { get; }
    public InMemoryTournamentRegistrationRepository Registrations { get; }
    public FakeGenderRepository Genders => Tournaments.Genders;
    public FakeCategoryRepository Categories { get; } = new();
    public InMemoryModalityRepository Modalities => Tournaments.Modalities;
    public SearchPlayersHandler SearchPlayers { get; }
    public GetPlayerHandler GetPlayer { get; }
    public CreatePlayerHandler CreatePlayer { get; }
    public UpdatePlayerHandler UpdatePlayer { get; }
    public ApprovePlayerHandler ApprovePlayer { get; }
    public RejectPlayerHandler RejectPlayer { get; }
    public ListEligibilityProfilesHandler ListProfiles { get; }
    public GetEligibilityProfileHandler GetProfile { get; }
    public CreateEligibilityProfileHandler CreateProfile { get; }
    public UpdateEligibilityProfileHandler UpdateProfile { get; }
    public DeleteEligibilityProfileHandler DeleteProfile { get; }
    public GetTournamentEligibilityProfileHandler GetTournamentProfile { get; }
    public SetTournamentEligibilityProfileHandler SetTournamentProfile { get; }
    public ListTournamentRegistrationsHandler ListRegistrations { get; }
    public GetTournamentRegistrationHandler GetRegistration { get; }
    public CreateTournamentRegistrationHandler CreateRegistration { get; }
    public TransitionTournamentRegistrationHandler Transition { get; }
    public SetTournamentRegistrationPaymentHandler Payment { get; }
    public SetTournamentRegistrationAvailabilityHandler SetAvailability { get; }
    public ListRegistrationDrawParticipantsHandler DrawParticipants { get; }
    public SetTournamentRegistrationsClosedHandler SetClosed { get; }
    public SetTournamentRegistrationSeedsHandler SetSeeds { get; }
    public SearchTeamsHandler SearchTeams { get; }
    public GetTeamHandler GetTeam { get; }
    public CreateTeamHandler CreateTeam { get; }
    public UpdateTeamHandler UpdateTeam { get; }
    public DeleteTeamHandler DeleteTeam { get; }
    public ApproveTeamHandler ApproveTeam { get; }
    public RejectTeamHandler RejectTeam { get; }
    public ISender Sender { get; }

    /// <summary>An organization of the caller's own tenant (admin caller).</summary>
    public async Task<Guid> OwnOrganizationAsync()
    {
        var tenant = Guid.NewGuid();
        var org = await Tournaments.Users.SeedOrganizationAsync(tenant, "Org A");
        await AdminTournamentsItemAccessTests.AuthenticateAsync(Tournaments, UserRole.Admin, tenant);
        return org.Id.Value;
    }

    /// <summary>An organization of another tenant; the caller is an admin of a different tenant.</summary>
    public async Task<Guid> ForeignOrganizationAsync()
    {
        var org = await Tournaments.Users.SeedOrganizationAsync(Guid.NewGuid(), "Foreign Org");
        await AdminTournamentsItemAccessTests.AuthenticateAsync(Tournaments, UserRole.Admin, Guid.NewGuid());
        return org.Id.Value;
    }

    /// <summary>A doubles tournament of <paramref name="organizationId"/> without gender or category rules.</summary>
    public async Task<TournamentAdminDto> TournamentAsync(
        Guid organizationId,
        int? maxPairs = null,
        Guid? modalityId = null,
        Guid? genderId = null,
        Guid? categoryId = null,
        decimal? fee = null,
        int categoryTolerance = 0)
    {
        var seeded = Tournaments.Tournaments.Seed(organizationId, "Open A");
        return await Tournaments.Tournaments.UpdateAsync(seeded with
        {
            MaxPairs = maxPairs,
            ModalityId = modalityId ?? DoublesModality,
            GenderId = genderId,
            CategoryId = categoryId,
            RegistrationFeePerPair = fee,
            CategoryTolerance = categoryTolerance,
        });
    }

    public Player SeedPlayer(
        Guid organizationId,
        string firstName,
        string lastName,
        string? club = null,
        Guid? gender = null,
        Guid? category = null,
        DateOnly? birthDate = null,
        string? email = null,
        bool isActive = true,
        PlayerStatus status = PlayerStatus.Active)
    {
        var player = Player.Reconstitute(
            PlayerId.New(),
            new OrganizationId(organizationId),
            null,
            new PlayerDetails(firstName, lastName, email, null, null, birthDate, gender, category, club),
            isActive,
            Now,
            Now,
            status,
            status == PlayerStatus.PendingApproval ? Now.AddDays(-1) : null);
        Players.Seed(player);
        return player;
    }

    /// <summary>A teams tournament of <paramref name="organizationId"/> for <paramref name="sportId"/> (default <see cref="Futbol"/>).</summary>
    public async Task<TournamentAdminDto> TeamsTournamentAsync(
        Guid organizationId,
        int? minMembers = null,
        int? maxMembers = null,
        Guid? sportId = null,
        int? maxPairs = null)
    {
        var seeded = await TournamentAsync(organizationId, maxPairs, TeamsModality);
        return await Tournaments.Tournaments.UpdateAsync(seeded with
        {
            SportId = sportId ?? Futbol,
            TeamMinMembers = minMembers,
            TeamMaxMembers = maxMembers,
        });
    }

    /// <summary>Enables <paramref name="sportIds"/> for the organization, as the organization sports endpoint does.</summary>
    public Task EnableSportsAsync(Guid organizationId, params Guid[] sportIds) =>
        OrganizationSports.SetEnabledSportsAsync(new OrganizationId(organizationId), sportIds.Select(id => new SportId(id)).ToList());

    /// <summary>A team of <paramref name="organizationId"/> (seeded, not a request write); default sport <see cref="Futbol"/>.</summary>
    public Team SeedTeam(
        Guid organizationId,
        string name,
        IReadOnlyList<Player> members,
        TeamStatus status = TeamStatus.Active,
        Guid? sportId = null,
        Player? captain = null,
        bool isActive = true)
    {
        var team = Team.Reconstitute(
            TeamId.New(),
            new OrganizationId(organizationId),
            new TeamDetails(name, new SportId(sportId ?? Futbol), null, null, null, members.Select(m => m.Id).ToList(), captain?.Id),
            isActive,
            status,
            status == TeamStatus.PendingApproval ? Now.AddDays(-1) : null,
            Now,
            Now);
        Teams.Seed(team);
        return team;
    }

    /// <summary><paramref name="count"/> new active players of <paramref name="organizationId"/> named <paramref name="prefix"/> 1..n.</summary>
    public IReadOnlyList<Player> SeedPlayers(Guid organizationId, string prefix, int count, PlayerStatus status = PlayerStatus.Active) =>
        Enumerable.Range(1, count).Select(n => SeedPlayer(organizationId, prefix, $"{n:00}", status: status)).ToList();

    /// <summary>The team registered at <paramref name="status"/> with its members as participants (seeded, not a request write).</summary>
    public TournamentRegistrationDetails SeedTeamRegistration(
        TournamentAdminDto tournament,
        RegistrationStatus status,
        Team team,
        bool publicNameConsent = false) =>
        Registrations.Seed(tournament, status, team.Members.Select(id => Players.Find(id)!).ToList(), teamId: team.Id, publicNameConsent: publicNameConsent);

    /// <summary>Two players of <paramref name="organizationId"/> registered at <paramref name="status"/> (seeded, not a request write).</summary>
    public TournamentRegistrationDetails SeedRegistration(
        TournamentAdminDto tournament,
        RegistrationStatus status,
        params Player[] players)
    {
        var members = players.Length > 0
            ? players
            : [SeedPlayer(tournament.OrganizationId, "Ana", $"Gil {Guid.NewGuid():N}"), SeedPlayer(tournament.OrganizationId, "Bea", $"Paz {Guid.NewGuid():N}")];
        return Registrations.Seed(tournament, status, members);
    }

    /// <summary>A registration of two new players at <paramref name="status"/> with <paramref name="seedRank"/> (seeded, not a request write).</summary>
    public TournamentRegistrationDetails SeedRegistration(TournamentAdminDto tournament, RegistrationStatus status, int? seedRank) =>
        Registrations.Seed(
            tournament,
            status,
            [SeedPlayer(tournament.OrganizationId, "Ana", $"Gil {Guid.NewGuid():N}"), SeedPlayer(tournament.OrganizationId, "Bea", $"Paz {Guid.NewGuid():N}")],
            seedRank);

    private static CategoryDto Category(Guid id, int level) => new(id, $"{level}ª", $"{level}ª", $"c{level}", level, true, level, Now, Now);

    /// <summary>Routes each request to the matching real handler.</summary>
    private sealed class HandlerSender(RegistrationsTestHarness h) : ISender
    {
        public async Task<TResponse> Send<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken = default)
        {
            object result = request switch
            {
                SearchPlayersQuery query => await h.SearchPlayers.Handle(query, cancellationToken),
                GetPlayerQuery query => await h.GetPlayer.Handle(query, cancellationToken),
                CreatePlayerCommand command => await h.CreatePlayer.Handle(command, cancellationToken),
                UpdatePlayerCommand command => await h.UpdatePlayer.Handle(command, cancellationToken),
                ApprovePlayerCommand command => await h.ApprovePlayer.Handle(command, cancellationToken),
                RejectPlayerCommand command => await h.RejectPlayer.Handle(command, cancellationToken),
                ListEligibilityProfilesQuery query => await h.ListProfiles.Handle(query, cancellationToken),
                GetEligibilityProfileQuery query => await h.GetProfile.Handle(query, cancellationToken),
                CreateEligibilityProfileCommand command => await h.CreateProfile.Handle(command, cancellationToken),
                UpdateEligibilityProfileCommand command => await h.UpdateProfile.Handle(command, cancellationToken),
                DeleteEligibilityProfileCommand command => await h.DeleteProfile.Handle(command, cancellationToken),
                GetTournamentEligibilityProfileQuery query => await h.GetTournamentProfile.Handle(query, cancellationToken),
                SetTournamentEligibilityProfileCommand command => await h.SetTournamentProfile.Handle(command, cancellationToken),
                GetTournamentByIdQuery query => await h.Tournaments.GetById.Handle(query, cancellationToken),
                UpdateTournamentCommand command => await h.Tournaments.Update.Handle(command, cancellationToken),
                ListTournamentRegistrationsQuery query => await h.ListRegistrations.Handle(query, cancellationToken),
                GetTournamentRegistrationQuery query => await h.GetRegistration.Handle(query, cancellationToken),
                CreateTournamentRegistrationCommand command => await h.CreateRegistration.Handle(command, cancellationToken),
                TransitionTournamentRegistrationCommand command => await h.Transition.Handle(command, cancellationToken),
                SetTournamentRegistrationPaymentCommand command => await h.Payment.Handle(command, cancellationToken),
                SetTournamentRegistrationAvailabilityCommand command => await h.SetAvailability.Handle(command, cancellationToken),
                ListRegistrationDrawParticipantsQuery query => await h.DrawParticipants.Handle(query, cancellationToken),
                SetTournamentRegistrationsClosedCommand command => await h.SetClosed.Handle(command, cancellationToken),
                SetTournamentRegistrationSeedsCommand command => await h.SetSeeds.Handle(command, cancellationToken),
                SearchTeamsQuery query => await h.SearchTeams.Handle(query, cancellationToken),
                GetTeamQuery query => await h.GetTeam.Handle(query, cancellationToken),
                CreateTeamCommand command => await h.CreateTeam.Handle(command, cancellationToken),
                UpdateTeamCommand command => await h.UpdateTeam.Handle(command, cancellationToken),
                DeleteTeamCommand command => await h.DeleteTeam.Handle(command, cancellationToken),
                ApproveTeamCommand command => await h.ApproveTeam.Handle(command, cancellationToken),
                RejectTeamCommand command => await h.RejectTeam.Handle(command, cancellationToken),
                CreateTournamentCommand command => await h.Tournaments.Create.Handle(command, cancellationToken),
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
/// Teams by id with the store's unique name (any case) per organization and sport, and its delete restriction (a team with
/// an active registration is in use). <see cref="Writes"/> lists accepted writes only.
/// </summary>
internal sealed class InMemoryTeamRepository : ITeamRepository
{
    private readonly Dictionary<TeamId, Team> _teams = [];

    public List<string> Writes { get; } = [];

    /// <summary>Whether a team is referenced by an active registration; set by the registration store.</summary>
    public Func<TeamId, bool> HasActiveRegistration { get; set; } = _ => false;

    public void Seed(Team team) => _teams[team.Id] = team;

    public Team? Find(TeamId id) => _teams.GetValueOrDefault(id);

    public IReadOnlyList<Team> All => _teams.Values.ToList();

    public Task<Team?> GetByIdAsync(OrganizationId organizationId, TeamId id, CancellationToken cancellationToken = default) =>
        Task.FromResult(_teams.TryGetValue(id, out var team) && team.OrganizationId == organizationId ? Copy(team) : null);

    public Task<PageResult<Team>> SearchAsync(TeamSearch search, CancellationToken cancellationToken = default)
    {
        var paging = new PageRequest(search.Page, search.PageSize).Normalize();
        var text = search.Text?.Trim();
        var matches = _teams.Values
            .Where(t => t.OrganizationId == search.OrganizationId)
            .Where(t => search.SportId is null || t.SportId == search.SportId)
            .Where(t => search.Statuses is null || search.Statuses.Contains(t.Status))
            .Where(t => string.IsNullOrEmpty(text) || t.Name.Contains(text, StringComparison.OrdinalIgnoreCase))
            .OrderBy(t => t.Name, StringComparer.Ordinal).ThenBy(t => t.Id.Value)
            .ToList();
        return Task.FromResult(new PageResult<Team>(
            matches.Skip(paging.Skip).Take(paging.PageSize).Select(Copy).ToList(), paging.Page, paging.PageSize, matches.Count));
    }

    public Task<IReadOnlyList<Team>> SearchApprovedAsync(
        OrganizationId organizationId,
        SportId sportId,
        string text,
        int limit,
        CancellationToken cancellationToken = default)
    {
        var needle = TextFolding.Fold(text) ?? string.Empty;
        return Task.FromResult<IReadOnlyList<Team>>(_teams.Values
            .Where(t => t.OrganizationId == organizationId && t.SportId == sportId && t.IsActive && t.Status == TeamStatus.Active)
            .Where(t => TextFolding.Fold(t.Name)?.Contains(needle, StringComparison.Ordinal) == true)
            .OrderBy(t => t.Name, StringComparer.Ordinal).ThenBy(t => t.Id.Value)
            .Take(limit)
            .Select(Copy)
            .ToList());
    }

    public Task<Team?> FindByNameAsync(OrganizationId organizationId, SportId sportId, string name, CancellationToken cancellationToken = default) =>
        Task.FromResult(_teams.Values.SingleOrDefault(t => t.OrganizationId == organizationId && t.SportId == sportId
            && Team.NormalizeName(t.Name) == Team.NormalizeName(name)) is { } team ? Copy(team) : null);

    public Task AddAsync(Team team, CancellationToken cancellationToken = default)
    {
        CheckUnique(team);
        Writes.Add($"add:{team.Id}");
        _teams[team.Id] = Copy(team);
        return Task.CompletedTask;
    }

    /// <summary>Writes the editable columns and the members; the stored status and pending time are kept, as the store does.</summary>
    public Task UpdateAsync(Team team, CancellationToken cancellationToken = default)
    {
        if (!_teams.TryGetValue(team.Id, out var stored) || stored.OrganizationId != team.OrganizationId)
            throw new PersistenceConflictException(TeamErrors.NotFound);

        CheckUnique(team);
        Writes.Add($"update:{team.Id}");
        _teams[team.Id] = Team.Reconstitute(
            team.Id, team.OrganizationId, Details(team), team.IsActive, stored.Status, stored.PendingSinceUtc, team.CreatedAtUtc, team.UpdatedAtUtc);
        return Task.CompletedTask;
    }

    public Task SetStatusAsync(Team team, CancellationToken cancellationToken = default)
    {
        if (!_teams.TryGetValue(team.Id, out var stored) || stored.OrganizationId != team.OrganizationId)
            throw new PersistenceConflictException(TeamErrors.NotFound);

        Writes.Add($"status:{team.Id}");
        _teams[team.Id] = Team.Reconstitute(
            stored.Id, stored.OrganizationId, Details(stored), stored.IsActive, team.Status, team.PendingSinceUtc, stored.CreatedAtUtc, team.UpdatedAtUtc);
        return Task.CompletedTask;
    }

    public Task<bool> DeleteAsync(OrganizationId organizationId, TeamId id, CancellationToken cancellationToken = default)
    {
        if (!_teams.TryGetValue(id, out var stored) || stored.OrganizationId != organizationId)
            return Task.FromResult(false);
        if (HasActiveRegistration(id))
            throw new PersistenceConflictException(TeamErrors.InUse);

        Writes.Add($"delete:{id}");
        _teams.Remove(id);
        return Task.FromResult(true);
    }

    private void CheckUnique(Team team)
    {
        if (_teams.Values.Any(t => t.OrganizationId == team.OrganizationId && t.SportId == team.SportId && t.Id != team.Id
                && Team.NormalizeName(t.Name) == Team.NormalizeName(team.Name)))
            throw new PersistenceConflictException(TeamErrors.NameTaken);
    }

    private static TeamDetails Details(Team t) => new(t.Name, t.SportId, t.CategoryId, t.LogoUrl, t.Notes, t.Members.ToList(), t.CaptainPlayerId);

    /// <summary>A detached copy, as a store read returns: changing it does not change the stored row.</summary>
    private static Team Copy(Team t) =>
        Team.Reconstitute(t.Id, t.OrganizationId, Details(t), t.IsActive, t.Status, t.PendingSinceUtc, t.CreatedAtUtc, t.UpdatedAtUtc);
}

/// <summary>Modalities by id, as the catalog repository answers them.</summary>
internal sealed class InMemoryModalityRepository : ITournamentModalityRepository
{
    public List<TournamentModalityDto> Items { get; } = [];

    public Task<TournamentModalityDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        Task.FromResult(Items.SingleOrDefault(m => m.Id == id));

    public Task<IReadOnlyList<TournamentModalityDto>> GetAllAsync(bool includeInactive, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    public Task<IReadOnlyList<TournamentModalityDto>> GetAllActiveAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();
    public Task<TournamentModalityDto?> GetByKeyAsync(string key, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    public Task<TournamentModalityDto> AddAsync(TournamentModalityDto modality, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    public Task<TournamentModalityDto> UpdateAsync(TournamentModalityDto modality, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    public Task DeleteAsync(Guid id, CancellationToken cancellationToken = default) => throw new NotSupportedException();
}

/// <summary>
/// Players by id with the store's unique rules (email lowercase and document per organization). <see cref="Writes"/>
/// lists accepted writes only.
/// </summary>
internal sealed class InMemoryPlayerRepository : IPlayerRepository
{
    private readonly Dictionary<PlayerId, Player> _players = [];

    public List<string> Writes { get; } = [];

    public void Seed(Player player) => _players[player.Id] = player;

    public Player? Find(PlayerId id) => _players.GetValueOrDefault(id);

    public Task<Player?> GetByIdAsync(OrganizationId organizationId, PlayerId id, CancellationToken cancellationToken = default) =>
        Task.FromResult(_players.TryGetValue(id, out var player) && player.OrganizationId == organizationId ? Copy(player) : null);

    public Task<IReadOnlyList<Player>> GetByIdsAsync(OrganizationId organizationId, IReadOnlyCollection<PlayerId> ids, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<Player>>(ids.Distinct()
            .Select(id => _players.GetValueOrDefault(id))
            .Where(p => p is not null && p.OrganizationId == organizationId)
            .Select(p => Copy(p!))
            .ToList());

    public Task<PageResult<Player>> SearchAsync(PlayerSearch search, CancellationToken cancellationToken = default)
    {
        var paging = new PageRequest(search.Page, search.PageSize).Normalize();
        var text = search.Text?.Trim();
        var matches = _players.Values
            .Where(p => p.OrganizationId == search.OrganizationId)
            .Where(p => search.IsActive is null || p.IsActive == search.IsActive)
            .Where(p => search.Statuses is null || search.Statuses.Contains(p.Status))
            .Where(p => string.IsNullOrEmpty(text)
                || new[] { p.FirstName, p.LastName, p.Email, p.DocumentId }.Any(v => v?.Contains(text, StringComparison.OrdinalIgnoreCase) == true))
            .OrderBy(p => p.LastName, StringComparer.Ordinal).ThenBy(p => p.FirstName, StringComparer.Ordinal).ThenBy(p => p.Id.Value)
            .ToList();
        return Task.FromResult(new PageResult<Player>(
            matches.Skip(paging.Skip).Take(paging.PageSize).Select(Copy).ToList(), paging.Page, paging.PageSize, matches.Count));
    }

    public Task<IReadOnlyList<Player>> SearchApprovedAsync(
        OrganizationId organizationId,
        string text,
        int limit,
        CancellationToken cancellationToken = default)
    {
        var needle = TextFolding.Fold(text) ?? string.Empty;
        return Task.FromResult<IReadOnlyList<Player>>(_players.Values
            .Where(p => p.OrganizationId == organizationId && p.IsActive && p.Status == PlayerStatus.Active)
            .Where(p => new[] { p.FirstName, p.LastName, p.DisplayName }.Any(v => TextFolding.Fold(v)?.Contains(needle, StringComparison.Ordinal) == true))
            .OrderBy(p => p.LastName, StringComparer.Ordinal).ThenBy(p => p.FirstName, StringComparer.Ordinal).ThenBy(p => p.Id.Value)
            .Take(limit)
            .Select(Copy)
            .ToList());
    }

    public Task SetStatusAsync(Player player, CancellationToken cancellationToken = default)
    {
        if (!_players.TryGetValue(player.Id, out var stored) || stored.OrganizationId != player.OrganizationId)
            throw new PersistenceConflictException(PlayerErrors.NotFound);

        Writes.Add($"status:{player.Id}");
        _players[player.Id] = Player.Reconstitute(
            stored.Id, stored.OrganizationId, stored.UserId,
            new PlayerDetails(stored.FirstName, stored.LastName, stored.Email, stored.Phone, stored.DocumentId, stored.BirthDate, stored.GenderId, stored.CategoryId, stored.Club),
            stored.IsActive, stored.CreatedAtUtc, player.UpdatedAtUtc, player.Status, player.PendingSinceUtc);
        return Task.CompletedTask;
    }

    public Task<Player?> FindByEmailAsync(OrganizationId organizationId, string email, CancellationToken cancellationToken = default) =>
        Task.FromResult(Player.NormalizeEmail(email) is { } normalized
            && _players.Values.SingleOrDefault(p => p.OrganizationId == organizationId && p.Email == normalized) is { } player
                ? Copy(player)
                : null);

    public Task<Player?> FindByDocumentAsync(OrganizationId organizationId, string documentId, CancellationToken cancellationToken = default) =>
        Task.FromResult(!string.IsNullOrWhiteSpace(documentId)
            && _players.Values.SingleOrDefault(p => p.OrganizationId == organizationId && p.DocumentId == documentId.Trim()) is { } player
                ? Copy(player)
                : null);

    public Task AddAsync(Player player, CancellationToken cancellationToken = default)
    {
        CheckUnique(player);
        Writes.Add($"add:{player.Id}");
        _players[player.Id] = player;
        return Task.CompletedTask;
    }

    /// <summary>Writes the editable columns; the stored status and pending time are kept, as the store does.</summary>
    public Task UpdateAsync(Player player, CancellationToken cancellationToken = default)
    {
        if (!_players.TryGetValue(player.Id, out var stored) || stored.OrganizationId != player.OrganizationId)
            throw new PersistenceConflictException(PlayerErrors.NotFound);

        CheckUnique(player);
        Writes.Add($"update:{player.Id}");
        _players[player.Id] = Player.Reconstitute(
            player.Id, player.OrganizationId, player.UserId,
            new PlayerDetails(player.FirstName, player.LastName, player.Email, player.Phone, player.DocumentId, player.BirthDate, player.GenderId, player.CategoryId, player.Club),
            player.IsActive, player.CreatedAtUtc, player.UpdatedAtUtc, stored.Status, stored.PendingSinceUtc);
        return Task.CompletedTask;
    }

    /// <summary>A detached copy, as a store read returns: changing it does not change the stored row.</summary>
    private static Player Copy(Player p) => Player.Reconstitute(
        p.Id, p.OrganizationId, p.UserId,
        new PlayerDetails(p.FirstName, p.LastName, p.Email, p.Phone, p.DocumentId, p.BirthDate, p.GenderId, p.CategoryId, p.Club),
        p.IsActive, p.CreatedAtUtc, p.UpdatedAtUtc, p.Status, p.PendingSinceUtc);

    private void CheckUnique(Player player)
    {
        var others = _players.Values.Where(p => p.OrganizationId == player.OrganizationId && p.Id != player.Id).ToList();
        if (player.Email is not null && others.Any(p => p.Email == player.Email))
            throw new PersistenceConflictException(PlayerErrors.EmailTaken);
        if (player.DocumentId is not null && others.Any(p => p.DocumentId == player.DocumentId))
            throw new PersistenceConflictException(PlayerErrors.DocumentTaken);
    }
}

/// <summary>
/// Profiles by id with the store's unique name (any case) per organization, the tournament references of
/// <c>tournaments.eligibility_profile_id</c> (foreign key to an existing profile, no row for an unknown tournament) and
/// its delete restriction. <see cref="BeforeNextWrite"/> commits a concurrent change before the next tournament write.
/// </summary>
internal sealed class InMemoryEligibilityProfileRepository(RecordingTournamentAdminRepository tournaments) : IEligibilityProfileRepository
{
    private readonly Dictionary<EligibilityProfileId, EligibilityProfile> _profiles = [];

    public Dictionary<Guid, EligibilityProfileId> TournamentProfiles { get; } = [];

    public List<string> Writes { get; } = [];

    public Action? BeforeNextWrite { get; set; }

    public EligibilityProfile? Find(EligibilityProfileId id) => _profiles.GetValueOrDefault(id);

    public void Seed(EligibilityProfile profile) => _profiles[profile.Id] = profile;

    /// <summary>Removes a profile as another writer would (no recorded write).</summary>
    public void Remove(EligibilityProfileId id) => _profiles.Remove(id);

    public Task<IReadOnlyList<EligibilityProfile>> ListByOrganizationAsync(OrganizationId organizationId, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<EligibilityProfile>>(_profiles.Values
            .Where(p => p.OrganizationId == organizationId)
            .OrderBy(p => p.Name, StringComparer.Ordinal)
            .ToList());

    public Task<EligibilityProfile?> GetByIdAsync(OrganizationId organizationId, EligibilityProfileId id, CancellationToken cancellationToken = default) =>
        Task.FromResult(_profiles.TryGetValue(id, out var profile) && profile.OrganizationId == organizationId
            ? EligibilityProfile.Reconstitute(profile.Id, profile.OrganizationId, profile.Name, profile.Description, profile.IsActive, profile.Slots, profile.CreatedAtUtc, profile.UpdatedAtUtc)
            : null);

    public Task<EligibilityProfileId?> GetTournamentProfileIdAsync(Guid tournamentId, CancellationToken cancellationToken = default) =>
        Task.FromResult(TournamentProfiles.TryGetValue(tournamentId, out var id) ? id : (EligibilityProfileId?)null);

    public async Task<bool> SetTournamentProfileIdAsync(
        Guid tournamentId,
        EligibilityProfileId? profileId,
        CancellationToken cancellationToken = default)
    {
        var concurrent = BeforeNextWrite;
        BeforeNextWrite = null;
        concurrent?.Invoke();

        if (await tournaments.GetByIdAsync(tournamentId, cancellationToken) is null)
            return false;
        if (profileId is { } id && !_profiles.ContainsKey(id))
            throw new PersistenceConflictException(EligibilityProfileErrors.NotFound);

        Writes.Add($"tournament:{tournamentId}:{(profileId is { } written ? written.ToString() : "none")}");
        if (profileId is { } assigned)
            TournamentProfiles[tournamentId] = assigned;
        else
            TournamentProfiles.Remove(tournamentId);
        return true;
    }

    public Task<EligibilityProfile> SaveAsync(EligibilityProfile profile, CancellationToken cancellationToken = default)
    {
        if (_profiles.TryGetValue(profile.Id, out var stored) && stored.OrganizationId != profile.OrganizationId)
            throw new PersistenceConflictException(EligibilityProfileErrors.NotFound);
        if (_profiles.Values.Any(p => p.OrganizationId == profile.OrganizationId && p.Id != profile.Id
                && string.Equals(p.Name, profile.Name, StringComparison.OrdinalIgnoreCase)))
            throw new PersistenceConflictException(EligibilityProfileErrors.NameTaken);

        Writes.Add($"save:{profile.Id}");
        _profiles[profile.Id] = profile;
        return Task.FromResult(profile);
    }

    public Task<bool> DeleteAsync(OrganizationId organizationId, EligibilityProfileId id, CancellationToken cancellationToken = default)
    {
        if (!_profiles.TryGetValue(id, out var stored) || stored.OrganizationId != organizationId)
            return Task.FromResult(false);
        if (TournamentProfiles.ContainsValue(id))
            throw new PersistenceConflictException(EligibilityProfileErrors.InUse);

        Writes.Add($"delete:{id}");
        _profiles.Remove(id);
        return Task.FromResult(true);
    }
}

/// <summary>
/// Registrations modelling the R1 store functions: every write locks nothing but re-applies the D2 rules on the current
/// rows (organization of the players, one active registration per player, capacity, expected revision) and bumps the
/// revision. <see cref="BeforeNextWrite"/> commits a concurrent change between the caller's read and its write.
/// <see cref="Writes"/> lists accepted writes, <see cref="RejectedWrites"/> the refused ones.
/// </summary>
internal sealed class InMemoryTournamentRegistrationRepository : ITournamentRegistrationRepository
{
    private readonly List<TournamentRegistration> _rows = [];
    private readonly InMemoryPlayerRepository players;
    private readonly RecordingTournamentAdminRepository tournaments;
    private readonly DateTime nowUtc;
    private readonly InMemoryTeamRepository teams;

    public InMemoryTournamentRegistrationRepository(
        InMemoryPlayerRepository players,
        RecordingTournamentAdminRepository tournaments,
        DateTime nowUtc,
        InMemoryTeamRepository teams)
    {
        this.players = players;
        this.tournaments = tournaments;
        this.nowUtc = nowUtc;
        this.teams = teams;
        teams.HasActiveRegistration = id => _rows.Any(r => r.TeamId == id && r.IsActive);
    }

    public List<string> Writes { get; } = [];

    public List<(string Write, string Code)> RejectedWrites { get; } = [];

    public List<RegistrationRequest> CreatedRequests { get; } = [];

    public Action? BeforeNextWrite { get; set; }

    /// <summary>Awaited once by the next tournament listing, so a test can hold one request mid-flight.</summary>
    public Func<Task>? BeforeNextList { get; set; }

    public TournamentRegistration? Find(Guid id) => _rows.SingleOrDefault(r => r.Id.Value == id);

    public TournamentRegistrationDetails Seed(
        TournamentAdminDto tournament,
        RegistrationStatus status,
        IReadOnlyList<Player> members,
        int? seedRank = null,
        TeamId? teamId = null,
        bool publicNameConsent = false)
    {
        var registration = TournamentRegistration.Reconstitute(
            TournamentRegistrationId.New(), new TournamentId(tournament.Id), new OrganizationId(tournament.OrganizationId),
            status, RegistrationSource.Admin, RegistrationPaymentStatus.NotRequired, null, null, publicNameConsent,
            members.Select((p, i) => new RegistrationParticipant(i + 1, p.Id)).ToList(), 0, nowUtc.AddMinutes(_rows.Count), nowUtc, seedRank,
            teamId: teamId);
        _rows.Add(registration);
        return Details(registration);
    }

    /// <summary>Replaces a stored registration at the next revision, as another writer would.</summary>
    public void SeedChange(Guid id, RegistrationStatus? status = null, RegistrationPaymentStatus? payment = null)
    {
        var r = Find(id)!;
        Replace(r, status ?? r.Status, payment ?? r.PaymentStatus);
    }

    public async Task<IReadOnlyList<TournamentRegistrationDetails>> ListByTournamentAsync(Guid tournamentId, RegistrationStatus? status = null, CancellationToken cancellationToken = default)
    {
        var gate = BeforeNextList;
        BeforeNextList = null;
        if (gate is not null)
            await gate();

        return _rows
            .Where(r => r.TournamentId.Value == tournamentId && (status is null || r.Status == status))
            .OrderBy(r => r.CreatedAtUtc).ThenBy(r => r.Id.Value)
            .Select(Details)
            .ToList();
    }

    public Task<IReadOnlyList<TournamentRegistrationDetails>> ListByPlayerAsync(
        Guid organizationId,
        PlayerId playerId,
        IReadOnlyCollection<RegistrationStatus> statuses,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<TournamentRegistrationDetails>>(_rows
            .Where(r => r.OrganizationId.Value == organizationId && statuses.Contains(r.Status) && r.Participants.Any(p => p.PlayerId == playerId))
            .OrderBy(r => r.CreatedAtUtc).ThenBy(r => r.Id.Value)
            .Select(Details)
            .ToList());

    public Task<IReadOnlyList<TournamentRegistrationDetails>> ListByTeamAsync(
        Guid organizationId,
        TeamId teamId,
        IReadOnlyCollection<RegistrationStatus> statuses,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<TournamentRegistrationDetails>>(_rows
            .Where(r => r.OrganizationId.Value == organizationId && statuses.Contains(r.Status) && r.TeamId == teamId)
            .OrderBy(r => r.CreatedAtUtc).ThenBy(r => r.Id.Value)
            .Select(Details)
            .ToList());

    public Task<TournamentRegistrationDetails?> GetAsync(Guid tournamentId, TournamentRegistrationId id, CancellationToken cancellationToken = default) =>
        Task.FromResult(_rows.SingleOrDefault(r => r.Id == id && r.TournamentId.Value == tournamentId) is { } r ? Details(r) : null);

    public async Task<TournamentRegistrationDetails> CreateAsync(RegistrationRequest request, CancellationToken cancellationToken = default)
    {
        RunConcurrentWrite();
        var tournament = await tournaments.GetByIdAsync(request.TournamentId.Value, cancellationToken);
        if (tournament is null)
            Reject("create", RegistrationErrors.TournamentNotFound);
        var organization = new OrganizationId(tournament!.OrganizationId);
        if (request.Participants.Any(p => players.Find(p.PlayerId) is not { } player || player.OrganizationId != organization))
            Reject("create", RegistrationErrors.PlayerNotFound);
        if (request.TeamId is { } team && _rows.Any(r => r.TournamentId == request.TournamentId && r.IsActive && r.TeamId == team))
            Reject("create", RegistrationErrors.TeamAlreadyRegistered);
        if (request.Participants.Any(p => _rows.Any(r => r.TournamentId == request.TournamentId && r.IsActive
                && r.Participants.Any(q => q.PlayerId == p.PlayerId))))
            Reject("create", RegistrationErrors.PlayerAlreadyRegistered);

        var admitted = RegistrationRules.Admit(request.RequestedStatus, Capacity(tournament));
        if (admitted.IsFailure)
            Reject("create", admitted.Error);

        var registration = TournamentRegistration.Reconstitute(
            TournamentRegistrationId.New(), request.TournamentId, organization, admitted.Value, request.Source, request.PaymentStatus,
            request.ContactEmail, request.Notes, request.PublicNameConsent, request.Participants, 0, nowUtc.AddMinutes(_rows.Count), nowUtc,
            requiresGenderReview: request.RequiresGenderReview, availability: request.Availability, teamId: request.TeamId);
        _rows.Add(registration);
        CreatedRequests.Add(request);
        Writes.Add("create");
        return Details(registration);
    }

    public async Task<TournamentRegistrationDetails> TransitionAsync(TournamentRegistrationVersion expected, RegistrationStatus status, CancellationToken cancellationToken = default)
    {
        var write = $"status:{status}";
        var stored = Expect(write, expected);
        var tournament = await tournaments.GetByIdAsync(stored.TournamentId.Value, cancellationToken);
        var check = stored.CheckTransition(status, Capacity(tournament!));
        if (check.IsFailure)
            Reject(write, check.Error);

        Writes.Add(write);
        return Details(Replace(stored, status, stored.PaymentStatus, status == RegistrationStatus.Confirmed ? stored.SeedRank : null));
    }

    public Task<TournamentRegistrationDetails> SetPaymentStatusAsync(TournamentRegistrationVersion expected, RegistrationPaymentStatus paymentStatus, CancellationToken cancellationToken = default)
    {
        var write = $"payment:{paymentStatus}";
        var stored = Expect(write, expected);
        Writes.Add(write);
        return Task.FromResult(Details(Replace(stored, stored.Status, paymentStatus)));
    }

    public Task<TournamentRegistrationDetails> SetAvailabilityAsync(
        TournamentRegistrationVersion expected,
        RegistrationAvailability? availability,
        CancellationToken cancellationToken = default)
    {
        var stored = Expect("availability", expected);
        Writes.Add("availability");
        return Task.FromResult(Details(Replace(stored, stored.Status, stored.PaymentStatus, stored.SeedRank, availability)));
    }

    public Task SetSeedRanksAsync(Guid tournamentId, IReadOnlyCollection<RegistrationSeed> seeds, CancellationToken cancellationToken = default)
    {
        RunConcurrentWrite();
        var rows = _rows.Where(r => r.TournamentId.Value == tournamentId).ToList();
        var changes = RegistrationSeeding.Apply(rows.Select(r => new RegistrationSeedState(r.Id, r.Status, r.SeedRank)).ToList(), seeds);
        if (changes.IsFailure)
            Reject("seeds", changes.Error);

        foreach (var (id, rank) in changes.Value)
        {
            var stored = rows.Single(r => r.Id == id);
            Replace(stored, stored.Status, stored.PaymentStatus, rank);
        }

        Writes.Add("seeds");
        return Task.CompletedTask;
    }

    public Task<int> CountAsync(Guid tournamentId, IReadOnlyCollection<RegistrationStatus> statuses, CancellationToken cancellationToken = default) =>
        Task.FromResult(_rows.Count(r => r.TournamentId.Value == tournamentId && (statuses.Count == 0 || statuses.Contains(r.Status))));

    private RegistrationCapacity Capacity(TournamentAdminDto tournament) => new(
        tournament.MaxPairs,
        _rows.Count(r => r.TournamentId.Value == tournament.Id && r.Status == RegistrationStatus.Confirmed),
        _rows.Count(r => r.TournamentId.Value == tournament.Id && r.Status == RegistrationStatus.Pending));

    private TournamentRegistration Expect(string write, TournamentRegistrationVersion expected)
    {
        RunConcurrentWrite();
        var stored = _rows.SingleOrDefault(r => r.Id == expected.RegistrationId);
        if (stored is null || stored.Revision != expected.Revision)
            Reject(write, RegistrationErrors.ConcurrentModification);
        return stored!;
    }

    private void RunConcurrentWrite()
    {
        var concurrent = BeforeNextWrite;
        BeforeNextWrite = null;
        concurrent?.Invoke();
    }

    private void Reject(string write, ZonarHub.Domain.Common.Error error)
    {
        RejectedWrites.Add((write, error.Code));
        throw new PersistenceConflictException(error);
    }

    private TournamentRegistration Replace(TournamentRegistration r, RegistrationStatus status, RegistrationPaymentStatus payment) =>
        Replace(r, status, payment, r.SeedRank);

    private TournamentRegistration Replace(TournamentRegistration r, RegistrationStatus status, RegistrationPaymentStatus payment, int? seedRank) =>
        Replace(r, status, payment, seedRank, r.Availability);

    private TournamentRegistration Replace(
        TournamentRegistration r, RegistrationStatus status, RegistrationPaymentStatus payment, int? seedRank, RegistrationAvailability? availability)
    {
        var updated = TournamentRegistration.Reconstitute(
            r.Id, r.TournamentId, r.OrganizationId, status, r.Source, payment, r.ContactEmail, r.Notes, r.PublicNameConsent,
            r.Participants, r.Revision + 1, r.CreatedAtUtc, nowUtc, seedRank,
            requiresGenderReview: r.RequiresGenderReview && status != RegistrationStatus.Confirmed, availability: availability, teamId: r.TeamId);
        _rows[_rows.IndexOf(r)] = updated;
        return updated;
    }

    private TournamentRegistrationDetails Details(TournamentRegistration r) => new(
        r,
        r.Participants.Select(p =>
        {
            var player = players.Find(p.PlayerId)!;
            return new RegisteredParticipant(
                p.SlotNumber, p.PlayerId, player.FirstName, player.LastName, player.Club, player.GenderId, player.CategoryId, player.BirthDate);
        }).ToList(),
        r.TeamId is { } id && teams.Find(id) is { } team ? new RegisteredTeam(team.Id, team.Name, team.Members.Count, team.Status) : null);
}
