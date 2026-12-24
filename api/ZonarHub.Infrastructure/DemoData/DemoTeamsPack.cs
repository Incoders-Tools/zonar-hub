using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ZonarHub.Application.Features.AdminTournaments;
using ZonarHub.Application.Features.AdminTournaments.GetById;
using ZonarHub.Application.Features.AdminTournaments.Update;
using ZonarHub.Application.Features.TournamentRegistrations;
using ZonarHub.Domain.Registrations;
using ZonarHub.Domain.Teams;
using ZonarHub.Infrastructure.Persistence.Relational;
using ZonarHub.Infrastructure.Persistence.Relational.Repositories.Registrations;

namespace ZonarHub.Infrastructure.DemoData;

/// <summary>
/// The <c>teams</c> demo pack, for an organization where the <c>multisport</c> pack ran before the API had teams: in the
/// pack's futbol and rugby tournaments it turns each registration of players into a real team registered with the same
/// status and seed rank.
/// </summary>
/// <remarks>
/// <para>For each tournament (key <see cref="DemoMultisportPack.Key"/> of a <see cref="DemoMultisportPack.TeamTournaments"/>
/// sport): when it has no member limits yet, it gets the pack's (<see cref="DemoMultisportPack.TeamTournaments"/>); then each
/// pending, confirmed or waitlisted registration without a team, in registration order, becomes a team named after its notes
/// (<see cref="DemoMultisportPack.TeamNotesPrefix"/> and the name) whose members are its participants in slot order, the
/// first one captain, with the notes <see cref="DemoDataSeeder.TeamNotes"/>. The old registration is cancelled through the
/// backoffice transition, the team is registered with the old status, contact, notes and name consent, and at the end the
/// converted confirmed registrations get their old seed ranks back.</para>
/// <para>Idempotency: a converted registration is cancelled and its replacement has a team, so a later run finds nothing
/// to convert, and limits already set are kept; such a run writes nothing. A demo team of the sport with the same name
/// (one left by a run that stopped halfway) is reused instead of created.</para>
/// <para>A registration without a team name in its notes or whose players are outside the member limits is reported and
/// left as it is, as is one whose team is refused or whose cancellation is refused. A team refused after its old
/// registration was cancelled is reported; that registration stays cancelled.</para>
/// </remarks>
internal static class DemoTeamsPack
{
    private const string Pack = DemoDataPacks.TeamsPack;

    private static readonly RegistrationStatus[] Converted =
        [RegistrationStatus.Confirmed, RegistrationStatus.Pending, RegistrationStatus.Waitlisted];

    /// <summary>Runs the pack for the organization of <paramref name="target"/>; returns its summary.</summary>
    public static async Task<string> SeedAsync(
        ZonarHubDbContext context,
        ServiceProvider services,
        DemoPackTarget target,
        TextWriter error,
        CancellationToken cancellationToken)
    {
        var summaries = new List<string>();
        var wrote = false;
        foreach (var (sportKey, size) in DemoMultisportPack.TeamTournaments)
        {
            var key = DemoMultisportPack.Key(sportKey);
            var tournament = await context.Tournaments.AsNoTracking()
                .Where(t => t.OrganizationId == target.OrganizationId && t.Key == key)
                .Select(t => new { t.Id, t.Name, t.SportId })
                .FirstOrDefaultAsync(cancellationToken);
            if (tournament is null)
                continue;

            var (summary, changed) = await ConvertAsync(
                context, services, target.OrganizationId, tournament.Id, tournament.SportId, size, error, cancellationToken);
            summaries.Add($"{tournament.Name}: {summary}");
            wrote |= changed;
        }

        if (summaries.Count == 0)
            return $"the organization has no team tournament of the '{DemoDataPacks.MultisportPack}' pack; nothing changed";

        return wrote ? string.Join("; ", summaries) : "nothing changed in the demo team tournaments";
    }

    /// <summary>Converts one tournament; returns its summary and whether anything was written.</summary>
    private static async Task<(string Summary, bool Wrote)> ConvertAsync(
        ZonarHubDbContext context,
        ServiceProvider services,
        Guid organizationId,
        Guid tournamentId,
        Guid sportId,
        DemoTeamSize size,
        TextWriter error,
        CancellationToken cancellationToken)
    {
        var (limits, limitsSet) = await EnsureLimitsAsync(services, tournamentId, size, cancellationToken);

        var statuses = Converted.ToDictionary(s => s.ToWireName(), s => s, StringComparer.Ordinal);
        var wires = statuses.Keys.ToList();
        var legacy = await context.TournamentRegistrations.AsNoTracking()
            .Where(r => r.TournamentId == tournamentId && r.TeamId == null && wires.Contains(r.Status))
            .OrderBy(r => r.CreatedAtUtc)
            .ThenBy(r => r.Id)
            .Select(r => new { r.Id, r.Status, r.Revision, r.Notes, r.ContactEmail, r.PublicNameConsent, r.SeedRank })
            .ToListAsync(cancellationToken);
        var ids = legacy.Select(r => r.Id).ToList();
        var participants = (await context.TournamentRegistrationParticipants.AsNoTracking()
                .Where(p => ids.Contains(p.RegistrationId))
                .Select(p => new { p.RegistrationId, p.SlotNumber, p.PlayerId })
                .ToListAsync(cancellationToken))
            .GroupBy(p => p.RegistrationId)
            .ToDictionary(g => g.Key, g => g.OrderBy(p => p.SlotNumber).Select(p => p.PlayerId).ToList());
        var demoTeams = await context.Teams.AsNoTracking()
            .Where(t => t.OrganizationId == organizationId && t.SportId == sportId && t.Notes == DemoDataSeeder.TeamNotes)
            .Select(t => new { t.Id, t.Name })
            .ToListAsync(cancellationToken);

        var converted = new List<(TournamentRegistrationResponse Registration, int? SeedRank)>();
        var notConverted = 0;
        var wrote = limitsSet;
        foreach (var registration in legacy)
        {
            var status = statuses[registration.Status];
            var members = participants.GetValueOrDefault(registration.Id) ?? [];
            var name = registration.Notes is { } notes && notes.StartsWith(DemoMultisportPack.TeamNotesPrefix, StringComparison.Ordinal)
                ? notes[DemoMultisportPack.TeamNotesPrefix.Length..].Trim()
                : string.Empty;
            var problem = name.Length == 0
                ? "its notes name no team"
                : !TeamSize.Allows(limits.Min, limits.Max, members.Count)
                    ? $"its {members.Count} player(s) are outside the member limits"
                    : null;
            if (problem is not null)
            {
                notConverted++;
                await error.WriteLineAsync(
                    $"Demo data pack '{Pack}': the {registration.Status} registration {registration.Id} was left as it is: {problem}.");
                continue;
            }

            var teamId = demoTeams.FirstOrDefault(t => string.Equals(t.Name, name, StringComparison.OrdinalIgnoreCase))?.Id;
            if (teamId is null)
            {
                var team = await DemoDataSeeder.CreateTeamAsync(services, organizationId, new DemoTeam(name, sportId), members, cancellationToken);
                if (team.IsFailure)
                {
                    notConverted++;
                    await error.WriteLineAsync(
                        $"Demo data pack '{Pack}': the team '{name}' was refused ({team.Error.Code}); its registration was left as it is.");
                    continue;
                }

                teamId = team.Value.Id;
                wrote = true;
            }

            var cancelled = await DemoDataSeeder.SendAsync(
                services,
                new TransitionTournamentRegistrationCommand(tournamentId, registration.Id, RegistrationStatus.Cancelled, registration.Revision),
                cancellationToken);
            if (cancelled.IsFailure)
            {
                notConverted++;
                await error.WriteLineAsync(
                    $"Demo data pack '{Pack}': the registration of '{name}' was not cancelled ({cancelled.Error.Code}); it was left as it is.");
                continue;
            }

            wrote = true;
            var registered = await DemoDataSeeder.RegisterAsync(
                services,
                tournamentId,
                status,
                requested => new CreateRegistrationBody(
                    Participants: null,
                    RegistrationApiNames.Name(requested),
                    registration.ContactEmail,
                    registration.Notes,
                    registration.PublicNameConsent,
                    TeamId: teamId),
                cancellationToken);
            if (registered.IsFailure)
            {
                notConverted++;
                await error.WriteLineAsync(
                    $"Demo data pack '{Pack}': the team '{name}' was not registered ({registered.Error.Code}); its former registration is cancelled.");
                continue;
            }

            converted.Add((registered.Value, registration.SeedRank));
        }

        var seeded = await RestoreSeedsAsync(services, tournamentId, converted, error, cancellationToken);
        return (Summary(limits, limitsSet, converted.Select(c => c.Registration).ToList(), seeded, notConverted), wrote);
    }

    /// <summary>
    /// The tournament's member limits: the pack's <paramref name="size"/> when it has none yet (written through the
    /// backoffice update), else the ones it has, which an organizer may have changed; and whether they were written.
    /// </summary>
    private static async Task<((int? Min, int? Max) Limits, bool Set)> EnsureLimitsAsync(
        ServiceProvider services,
        Guid tournamentId,
        DemoTeamSize size,
        CancellationToken cancellationToken)
    {
        var read = await DemoDataSeeder.SendAsync(services, new GetTournamentByIdQuery(tournamentId), cancellationToken);
        if (read.IsFailure)
            throw new InvalidOperationException($"the tournament {tournamentId} was not read ({read.Error.Code}).");

        var t = read.Value;
        if (t.TeamMinMembers is not null || t.TeamMaxMembers is not null)
            return ((t.TeamMinMembers, t.TeamMaxMembers), false);

        var updated = await DemoDataSeeder.SendAsync(services, ToUpdate(t, size), cancellationToken);
        if (updated.IsFailure)
            throw new InvalidOperationException($"the member limits of the tournament '{t.Name}' were refused ({updated.Error.Code}).");

        return ((size.Min, size.Max), true);
    }

    /// <summary>The update that keeps everything of <paramref name="t"/> and sets the member limits.</summary>
    private static UpdateTournamentCommand ToUpdate(TournamentResponse t, DemoTeamSize size) => new(
        t.Id,
        t.Name,
        t.Key,
        t.ComplexId,
        t.SportId,
        t.CategoryId,
        t.GenderId,
        t.ModalityId,
        t.TournamentTypeId,
        t.RuleSetId,
        t.Status,
        t.StartDate,
        t.EndDate,
        t.RegistrationStartDate,
        t.RegistrationEndDate,
        t.MaxPairs,
        t.Description,
        t.Rules,
        t.ImageUrl,
        t.CoverImageUrl,
        t.RegistrationFeePerPair,
        t.PrizeMoney,
        t.PointsToAward,
        t.SumValue,
        t.Observations,
        t.IsActive,
        t.SelectedCourtIds,
        t.IsPublic,
        t.CategoryTolerance,
        size.Min,
        size.Max);

    /// <summary>Gives the converted confirmed registrations their former seed ranks; the count set.</summary>
    private static async Task<int> RestoreSeedsAsync(
        ServiceProvider services,
        Guid tournamentId,
        IReadOnlyList<(TournamentRegistrationResponse Registration, int? SeedRank)> converted,
        TextWriter error,
        CancellationToken cancellationToken)
    {
        var seeds = converted
            .Where(c => c.SeedRank is not null && c.Registration.Status == RegistrationApiNames.Name(RegistrationStatus.Confirmed))
            .Select(c => new RegistrationSeedBody(c.Registration.Id, c.SeedRank))
            .ToList();
        if (seeds.Count == 0)
            return 0;

        var set = await DemoDataSeeder.SendAsync(services, new SetTournamentRegistrationSeedsCommand(tournamentId, seeds), cancellationToken);
        if (set.IsSuccess)
            return seeds.Count;

        await error.WriteLineAsync($"Demo data pack '{Pack}': the seed ranks were not restored ({set.Error.Code}).");
        return 0;
    }

    private static string Summary(
        (int? Min, int? Max) limits,
        bool limitsSet,
        IReadOnlyList<TournamentRegistrationResponse> converted,
        int seeded,
        int notConverted)
    {
        int Count(RegistrationStatus status) => converted.Count(r => r.Status == RegistrationApiNames.Name(status));
        static string Bound(int? value) => value?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "none";

        var text = $"member limits {(limitsSet ? "set to" : "kept at")} {Bound(limits.Min)} to {Bound(limits.Max)}, " +
            $"{converted.Count} registration(s) converted to teams: {Count(RegistrationStatus.Confirmed)} confirmed ({seeded} seeded), " +
            $"{Count(RegistrationStatus.Pending)} pending, {Count(RegistrationStatus.Waitlisted)} waitlisted";
        return notConverted == 0 ? text : $"{text}; {notConverted} not converted";
    }
}
