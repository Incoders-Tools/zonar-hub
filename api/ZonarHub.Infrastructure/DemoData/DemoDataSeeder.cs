using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ZonarHub.Application;
using ZonarHub.Application.Abstractions;
using ZonarHub.Application.Features.Players;
using ZonarHub.Application.Features.Teams;
using ZonarHub.Application.Features.TournamentRegistrations;
using ZonarHub.Domain.Common;
using ZonarHub.Domain.Registrations;
using ZonarHub.Infrastructure.Bootstrap;
using ZonarHub.Infrastructure.Caching;
using ZonarHub.Infrastructure.Persistence;
using ZonarHub.Infrastructure.Persistence.Relational;
using ZonarHub.Infrastructure.Time;

namespace ZonarHub.Infrastructure.DemoData;

/// <summary>
/// Seeds example players and registrations into the tournament whose public slug is <c>DemoData:TournamentSlug</c>, for
/// testing the registration flows on a development environment; the <c>--migrate</c> command runs it after the system
/// administrator bootstrap. Without the setting it does nothing.
/// </summary>
/// <remarks>
/// <para>Idempotency: the organization's players are the marker. When the tournament's organization already has a player
/// with a demo email (<c>demo+N@zonarhub.test</c>, <see cref="DemoDataRoster.Email"/>), nothing is written, so every later
/// container start is a no-op and a run that stopped halfway is never repeated on top of itself.</para>
/// <para>Writes go through the same use cases as the backoffice (<see cref="CreatePlayerCommand"/>,
/// <see cref="CreateTournamentRegistrationCommand"/>, <see cref="TransitionTournamentRegistrationCommand"/> and
/// <see cref="SetTournamentRegistrationSeedsCommand"/>), so capacity, eligibility, statuses and revisions are the
/// store's own; they act as an existing active system administrator (<see cref="DemoDataActor"/>), and without one
/// nothing is seeded. A registration the rules refuse is reported by its error code and the others go on.</para>
/// <para>The migrations already succeeded, so no problem here fails the deploy: it is reported on the error output by
/// setting name, and the exit code stays 0.</para>
/// </remarks>
internal static class DemoDataSeeder
{
    internal const string TournamentSlugSetting = "DemoData:TournamentSlug";

    /// <summary>Seed ranks given to the first confirmed demo registrations.</summary>
    internal const int SeededRegistrations = 4;

    internal const string Notes = "Demo: inscripción de ejemplo";

    /// <summary>The notes of every demo team: the mark that tells it from a real one.</summary>
    internal const string TeamNotes = "Demo: equipo de ejemplo";

    private const string SystemAdminRole = "system_admin";

    public static async Task RunAsync(
        ZonarHubDbContext context,
        IConfiguration configuration,
        TextWriter output,
        TextWriter error,
        CancellationToken cancellationToken)
    {
        var slug = configuration[TournamentSlugSetting]?.Trim();
        if (string.IsNullOrEmpty(slug))
            return;

        try
        {
            var tournament = await context.Tournaments.AsNoTracking()
                .Where(t => t.PublicSlug == slug)
                .Select(t => new { t.Id, t.OrganizationId, t.GenderId, t.CategoryId, t.ModalityId })
                .FirstOrDefaultAsync(cancellationToken);
            if (tournament is null)
            {
                await error.WriteLineAsync(
                    $"Demo data skipped: no tournament has the public slug '{slug}' from {TournamentSlugSetting}.");
                return;
            }

            if (await context.Players.AsNoTracking().AnyAsync(
                    p => p.OrganizationId == tournament.OrganizationId
                        && p.Email != null
                        && p.Email.StartsWith(DemoDataRoster.EmailPrefix)
                        && p.Email.EndsWith(DemoDataRoster.EmailDomain),
                    cancellationToken))
            {
                await output.WriteLineAsync(
                    $"Demo data: the organization of the tournament from {TournamentSlugSetting} already has demo players; nothing changed.");
                return;
            }

            var actor = await FindActorAsync(context, configuration, cancellationToken);
            if (actor is null)
            {
                await error.WriteLineAsync(
                    "Demo data skipped: no active system administrator exists to act as; set " +
                    $"{SystemAdminBootstrap.EmailSetting} so the bootstrap creates one.");
                return;
            }

            var genders = await context.Genders.AsNoTracking()
                .Where(g => g.IsActive && g.AppliesToPlayers)
                .ToDictionaryAsync(g => g.Key, g => g.Id, cancellationToken);
            var categories = await context.Categories.AsNoTracking()
                .Where(c => c.IsActive)
                .OrderBy(c => c.Level)
                .Select(c => new { c.Id, c.Level })
                .ToListAsync(cancellationToken);
            var modalityKey = tournament.ModalityId is { } modalityId
                ? await context.TournamentModalities.AsNoTracking()
                    .Where(m => m.Id == modalityId)
                    .Select(m => m.Key)
                    .FirstOrDefaultAsync(cancellationToken)
                : null;

            Guid? Gender(string key) => genders.TryGetValue(key, out var id) ? id : null;

            await using var services = BuildServices(configuration, actor.Value);
            var today = DateOnly.FromDateTime(services.GetRequiredService<IClock>().UtcNow);
            var required = RegistrationEligibility.TournamentSlots(modalityKey, tournament.GenderId, tournament.CategoryId)
                .Count(slot => slot.Required);
            var roster = DemoDataRoster.Build(new DemoRosterInput(
                required > 0 ? required : 2,
                // A gender that does not apply to players (mixed) restricts nothing: pairs of a man and a woman.
                genders.ContainsValue(tournament.GenderId ?? Guid.Empty) ? tournament.GenderId : null,
                tournament.CategoryId,
                Gender("male"),
                Gender("female"),
                Gender("unspecified"),
                categories.Select(c => (c.Id, c.Level)).ToList(),
                today));

            var summary = await SeedAsync(services, tournament.Id, tournament.OrganizationId, roster, error, cancellationToken);
            await output.WriteLineAsync($"Demo data: seeded the tournament from {TournamentSlugSetting} with {summary}.");
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // The migrations already succeeded; a failed seeding is reported without failing the deploy. Provider
            // messages name the failing step, never the connection string's credentials.
            await error.WriteLineAsync($"Demo data from {TournamentSlugSetting} failed: {exception.Message}");
        }
    }

    /// <summary>The system administrator from the bootstrap setting when it is one, else the oldest active one.</summary>
    internal static async Task<Guid?> FindActorAsync(
        ZonarHubDbContext context,
        IConfiguration configuration,
        CancellationToken cancellationToken)
    {
        var admins = await context.Users.AsNoTracking()
            .Where(u => u.Role == SystemAdminRole && u.IsActive)
            .OrderBy(u => u.CreatedAtUtc)
            .Select(u => new { u.Id, u.Email })
            .ToListAsync(cancellationToken);
        var bootstrapEmail = configuration[SystemAdminBootstrap.EmailSetting]?.Trim();

        return (admins.FirstOrDefault(a => string.Equals(a.Email, bootstrapEmail, StringComparison.OrdinalIgnoreCase))
            ?? admins.FirstOrDefault())?.Id;
    }

    /// <summary>The application use cases over the relational store, outside the web host.</summary>
    internal static ServiceProvider BuildServices(IConfiguration configuration, Guid actorId)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddApplication();
        services.AddPersistence(configuration);
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IClock, SystemClock>();
        services.AddSingleton<ICacheStore, MemoryCacheStore>();
        services.AddSingleton<ICurrentUser>(new DemoDataActor(actorId));

        return services.BuildServiceProvider();
    }

    /// <summary>
    /// Creates the roster's players, then its registrations (each moved to its target status; an entry with a team creates
    /// the team first and registers it) and the seed ranks of the first confirmed ones; returns the summary of what was
    /// written. A refused player throws, a refused team or registration is reported and the others go on.
    /// </summary>
    internal static async Task<string> SeedAsync(
        ServiceProvider services,
        Guid tournamentId,
        Guid organizationId,
        DemoRoster roster,
        TextWriter error,
        CancellationToken cancellationToken)
    {
        var playerIds = new List<Guid>();
        foreach (var player in roster.Players)
        {
            var created = await SendAsync(services, new CreatePlayerCommand(organizationId, player), cancellationToken);
            if (created.IsFailure)
                throw new InvalidOperationException($"the player {player.Email} was refused ({created.Error.Code}).");

            playerIds.Add(created.Value.Id);
        }

        var registrations = new List<TournamentRegistrationResponse>();
        var refused = 0;
        foreach (var entry in roster.Entries)
        {
            var registration = await RegisterEntryAsync(services, tournamentId, organizationId, entry, roster, playerIds, cancellationToken);
            if (registration.IsFailure)
            {
                refused++;
                await error.WriteLineAsync(
                    $"Demo data: a {RegistrationApiNames.Name(entry.Target)} registration was refused ({registration.Error.Code}).");
                continue;
            }

            registrations.Add(registration.Value);
        }

        var seeded = await SeedRanksAsync(services, tournamentId, registrations, error, cancellationToken);
        return Summary(roster.Players.Count, registrations, seeded, refused);
    }

    /// <summary>Registers one roster entry: its players, or the team it creates from them.</summary>
    private static async Task<Result<TournamentRegistrationResponse>> RegisterEntryAsync(
        ServiceProvider services,
        Guid tournamentId,
        Guid organizationId,
        DemoEntry entry,
        DemoRoster roster,
        IReadOnlyList<Guid> playerIds,
        CancellationToken cancellationToken)
    {
        var members = entry.PlayerIndexes.Select(index => playerIds[index]).ToList();
        Guid? teamId = null;
        if (entry.Team is { } team)
        {
            var created = await CreateTeamAsync(services, organizationId, team, members, cancellationToken);
            if (created.IsFailure)
                return Result.Failure<TournamentRegistrationResponse>(created.Error);

            teamId = created.Value.Id;
        }

        // The first participant with an email is the contact; a registration whose players have none has no contact.
        var contact = entry.PlayerIndexes.Select(index => roster.Players[index].Email).FirstOrDefault(email => email is not null);
        return await RegisterAsync(
            services,
            tournamentId,
            entry.Target,
            status => new CreateRegistrationBody(
                // A team registration takes its participants from the team's members.
                teamId is null ? members.Select((id, slot) => new RegistrationParticipantBody(slot + 1, id)).ToList() : null,
                RegistrationApiNames.Name(status),
                contact,
                entry.Notes ?? Notes,
                PublicNameConsent: true,
                TeamId: teamId),
            cancellationToken);
    }

    /// <summary>
    /// Creates an active demo team of the organization (notes <see cref="TeamNotes"/>) whose captain is its first member,
    /// through the backoffice use case.
    /// </summary>
    internal static Task<Result<TeamResponse>> CreateTeamAsync(
        ServiceProvider services,
        Guid organizationId,
        DemoTeam team,
        IReadOnlyList<Guid> memberIds,
        CancellationToken cancellationToken) =>
        SendAsync(
            services,
            new CreateTeamCommand(organizationId, new TeamBody(
                team.Name,
                team.SportId,
                Notes: TeamNotes,
                MemberPlayerIds: memberIds,
                CaptainPlayerId: memberIds.Count > 0 ? memberIds[0] : null)),
            cancellationToken);

    /// <summary>
    /// Creates a registration that should end in <paramref name="target"/>: a confirmed target is requested confirmed (and
    /// pending instead when no place is free), any other pending; then it moves to a waitlisted or cancelled target.
    /// </summary>
    /// <param name="body">The request body for the requested status.</param>
    internal static async Task<Result<TournamentRegistrationResponse>> RegisterAsync(
        ServiceProvider services,
        Guid tournamentId,
        RegistrationStatus target,
        Func<RegistrationStatus, CreateRegistrationBody> body,
        CancellationToken cancellationToken)
    {
        var requested = target == RegistrationStatus.Confirmed ? RegistrationStatus.Confirmed : RegistrationStatus.Pending;

        Task<Result<TournamentRegistrationResponse>> Create(RegistrationStatus status) => SendAsync(
            services, new CreateTournamentRegistrationCommand(tournamentId, body(status)), cancellationToken);

        var created = await Create(requested);
        if (created.IsFailure && created.Error == RegistrationErrors.CapacityReached && requested == RegistrationStatus.Confirmed)
            created = await Create(RegistrationStatus.Pending);

        return created.IsSuccess
            ? await MoveToTargetAsync(services, tournamentId, target, created.Value, cancellationToken)
            : created;
    }

    /// <summary>
    /// Moves a pending registration to a waitlisted or cancelled target (the store may already have waitlisted it when
    /// the places were taken); other targets keep the status the store chose.
    /// </summary>
    private static async Task<Result<TournamentRegistrationResponse>> MoveToTargetAsync(
        ServiceProvider services,
        Guid tournamentId,
        RegistrationStatus target,
        TournamentRegistrationResponse registration,
        CancellationToken cancellationToken)
    {
        if (target is not (RegistrationStatus.Waitlisted or RegistrationStatus.Cancelled)
            || registration.Status == RegistrationApiNames.Name(target))
            return Result.Success(registration);

        return await SendAsync(
            services,
            new TransitionTournamentRegistrationCommand(tournamentId, registration.Id, target, registration.Revision),
            cancellationToken);
    }

    /// <summary>Seed ranks 1 to <see cref="SeededRegistrations"/> for the first confirmed demo registrations; the count set.</summary>
    private static async Task<int> SeedRanksAsync(
        ServiceProvider services,
        Guid tournamentId,
        IReadOnlyList<TournamentRegistrationResponse> registrations,
        TextWriter error,
        CancellationToken cancellationToken)
    {
        var seeds = registrations
            .Where(r => r.Status == RegistrationApiNames.Name(RegistrationStatus.Confirmed))
            .Take(SeededRegistrations)
            .Select((r, index) => new RegistrationSeedBody(r.Id, index + 1))
            .ToList();
        if (seeds.Count == 0)
            return 0;

        var set = await SendAsync(services, new SetTournamentRegistrationSeedsCommand(tournamentId, seeds), cancellationToken);
        if (set.IsSuccess)
            return seeds.Count;

        await error.WriteLineAsync($"Demo data: the seed ranks were not set ({set.Error.Code}).");
        return 0;
    }

    /// <summary>Sends one command in its own scope, as one request of the backoffice would.</summary>
    internal static async Task<TResponse> SendAsync<TResponse>(
        ServiceProvider services,
        IRequest<TResponse> command,
        CancellationToken cancellationToken)
    {
        await using var scope = services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ISender>().Send(command, cancellationToken);
    }

    private static string Summary(
        int players,
        IReadOnlyList<TournamentRegistrationResponse> registrations,
        int seeded,
        int refused)
    {
        int Count(RegistrationStatus status) => registrations.Count(r => r.Status == RegistrationApiNames.Name(status));

        var text = $"{players} player(s) and {registrations.Count} registration(s): " +
            $"{Count(RegistrationStatus.Confirmed)} confirmed ({seeded} seeded), " +
            $"{Count(RegistrationStatus.Pending)} pending, {Count(RegistrationStatus.Waitlisted)} waitlisted, " +
            $"{Count(RegistrationStatus.Cancelled)} cancelled; {registrations.Count(r => r.RequiresGenderReview)} for gender review";
        return refused == 0 ? text : $"{text}; {refused} refused";
    }
}
