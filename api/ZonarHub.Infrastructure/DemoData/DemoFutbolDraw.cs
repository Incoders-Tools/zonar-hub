using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ZonarHub.Application.Abstractions;
using ZonarHub.Application.Features.TournamentDraws;
using ZonarHub.Application.Features.TournamentDraws.Results;
using ZonarHub.Application.Features.TournamentDraws.Save;
using ZonarHub.Application.Features.TournamentDraws.Status;
using ZonarHub.Application.Features.TournamentRegistrations;
using ZonarHub.Domain.Common;
using ZonarHub.Domain.Draws;
using ZonarHub.Domain.Draws.Results;
using ZonarHub.Domain.Registrations;
using ZonarHub.Infrastructure.Persistence.Relational;
using ZonarHub.Infrastructure.Persistence.Relational.Repositories.Registrations;

namespace ZonarHub.Infrastructure.DemoData;

/// <summary>
/// The futbol draw step of the <c>multisport</c> and <c>teams</c> packs: gives the pack's futbol tournament (key
/// <see cref="DemoMultisportPack.Key"/> of <c>futbol</c>) a published round-robin goals draw of its confirmed teams, with
/// a 3-1 win, a 1-1 draw and the other matches left to play, so the goals standings and statistics have data.
/// </summary>
/// <remarks>
/// <para>It runs at the end of both packs, also when the <c>multisport</c> pack finds its marker and seeds nothing, so
/// whichever runs first with the teams in place draws. It does nothing when the organization has no such tournament or
/// the tournament already has a draw (draft or published, the demo's or an organizer's): that is its idempotency. While
/// the tournament has fewer than <see cref="MinimumTeams"/> confirmed registrations, or a confirmed one without a team
/// (registrations of players the <c>teams</c> pack has not converted yet), it reports that and writes nothing.</para>
/// <para>Writes go through the backoffice use cases: the confirmed registrations as draw participants
/// (<see cref="ListRegistrationDrawParticipantsQuery"/>, registration ids kept), the draw saved
/// (<see cref="SaveTournamentDrawCommand"/>, seeded with <see cref="Seed"/>) and published
/// (<see cref="SetTournamentDrawStatusCommand"/>), and the results recorded (<see cref="RecordMatchResultCommand"/>) on the
/// first two matches in round order. A refused step throws with the error's code and message key, so the pack reports
/// the failure; a draw saved before the failure is left as it is and a later run skips it.</para>
/// </remarks>
internal static class DemoFutbolDraw
{
    /// <summary>The fewest confirmed teams the step draws.</summary>
    internal const int MinimumTeams = 3;

    /// <summary>The draw seed, so the demo draw is the same on every database.</summary>
    internal const string Seed = "2026";

    /// <summary>The goals recorded, in match order: a home win and a draw.</summary>
    private static readonly GoalScoreBody[] Scores = [new(3, 1), new(1, 1)];

    /// <summary>Runs the step for the organization of <paramref name="target"/>; its summary, or null when it did nothing.</summary>
    public static async Task<string?> SeedAsync(
        ZonarHubDbContext context,
        ServiceProvider services,
        DemoPackTarget target,
        CancellationToken cancellationToken)
    {
        var key = DemoMultisportPack.Key("futbol");
        var tournament = await context.Tournaments.AsNoTracking()
            .Where(t => t.OrganizationId == target.OrganizationId && t.Key == key)
            .Select(t => new { t.Id, t.Name })
            .FirstOrDefaultAsync(cancellationToken);
        if (tournament is null
            || await context.TournamentDraws.AsNoTracking().AnyAsync(d => d.TournamentId == tournament.Id, cancellationToken))
            return null;

        var confirmed = RegistrationStatus.Confirmed.ToWireName();
        var registrations = await context.TournamentRegistrations.AsNoTracking()
            .Where(r => r.TournamentId == tournament.Id && r.Status == confirmed)
            .Select(r => r.TeamId)
            .ToListAsync(cancellationToken);
        var teams = registrations.Count(teamId => teamId is not null);
        var players = registrations.Count - teams;
        if (teams < MinimumTeams || players > 0)
            return $"{tournament.Name}: the demo draw waits for {MinimumTeams} or more confirmed registrations, all of teams " +
                $"(it has {teams} of teams and {players} of players); nothing changed";

        var participants = Required(
            await DemoDataSeeder.SendAsync(services, new ListRegistrationDrawParticipantsQuery(tournament.Id), cancellationToken),
            tournament.Name,
            "participants were not read");
        Required(
            await DemoDataSeeder.SendAsync(services, new SaveTournamentDrawCommand(tournament.Id, new TournamentDrawRequestBody(
                DrawFormat.RoundRobin.ToWireName(),
                ParticipationFormat.Team.ToWireName(),
                new DrawRandomizationBody(RandomizationMode.Seeded.ToWireName(), Seed),
                new DrawOptionsBody(
                    RoundRobin: new RoundRobinOptionsBody(Legs: 1),
                    Scoring: new ScoringOptionsBody(Kind: ScoringKind.Goals.ToWireName())),
                participants.ToList())), cancellationToken),
            tournament.Name,
            "draw was refused");
        var published = Required(
            await DemoDataSeeder.SendAsync(
                services, new SetTournamentDrawStatusCommand(tournament.Id, TournamentDrawStatus.Published), cancellationToken),
            tournament.Name,
            "draw was not published");

        var matches = published.Phases
            .SelectMany(phase => phase.Rounds)
            .OrderBy(round => round.Number)
            .SelectMany(round => round.Matches.OrderBy(match => match.Number))
            .ToList();
        foreach (var (match, goals) in matches.Zip(Scores))
        {
            Required(
                await DemoDataSeeder.SendAsync(
                    services,
                    new RecordMatchResultCommand(tournament.Id, match.Id, new MatchResultBody(MatchStatus.Completed.ToWireName(), [], null, Goals: goals)),
                    cancellationToken),
                tournament.Name,
                $"result of the match {match.Id} was refused");
        }

        var recorded = Math.Min(matches.Count, Scores.Length);
        return $"{tournament.Name}: published a round-robin goals draw of {participants.Count} team(s) with {recorded} result(s), " +
            $"{string.Join(" and ", Scores.Take(recorded).Select(g => $"{g.Home}-{g.Away}"))}; " +
            $"{matches.Count - recorded} match(es) left to play";
    }

    private static T Required<T>(Result<T> result, string tournament, string what) =>
        result.IsSuccess
            ? result.Value
            : throw new InvalidOperationException(
                $"the demo draw of '{tournament}': the {what} ({result.Error.Code}, {result.Error.MessageKey}).");
}
