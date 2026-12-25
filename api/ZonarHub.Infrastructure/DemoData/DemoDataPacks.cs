using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ZonarHub.Infrastructure.Bootstrap;
using ZonarHub.Infrastructure.Persistence.Relational;

namespace ZonarHub.Infrastructure.DemoData;

/// <summary>The tournament from <c>DemoData:TournamentSlug</c> that names the organization a pack seeds.</summary>
internal sealed record DemoPackTarget(Guid TournamentId, Guid OrganizationId, Guid SportId, Guid? GenderId, Guid? CategoryId);

/// <summary>
/// Seeds the extra demo data packs listed in <c>DemoData:Packs</c> (a comma list, any case; known packs:
/// <see cref="MultisportPack"/> and <see cref="TeamsPack"/>, run in the listed order) into the organization of the
/// tournament from <c>DemoData:TournamentSlug</c>; the <c>--migrate</c> command runs it after <see cref="DemoDataSeeder"/>.
/// Without either setting it does nothing.
/// </summary>
/// <remarks>
/// <para>Idempotency, per pack and organization: every tournament a pack creates has the key <c>demo-&lt;pack&gt;-...</c>
/// (<see cref="MarkerPrefix"/>), unique in the organization. A pack whose organization already has a tournament with that
/// key prefix writes nothing. The tournaments are the pack's first non-repeatable writes (enabling sports and the demo
/// complex are reused when present), so a run that stopped halfway is never repeated on top of itself. A pack that creates
/// no tournament (<see cref="TeamsPack"/>) carries its own idempotency instead.</para>
/// <para>A pack may end with a step that keeps its own idempotency and runs after the pack's seeding, also when the
/// marker made the pack seed nothing: both packs end with <see cref="DemoFutbolDraw"/>, so the futbol demo is drawn by
/// whichever pack finds its teams in place first (with <c>multisport,teams</c> on an organization whose registrations
/// are still of players, the <c>teams</c> pack draws right after converting them). A step's summary is its own line.</para>
/// <para>Writes go through the backoffice use cases, acting as <see cref="DemoDataSeeder"/> does. An unknown pack is
/// reported and skipped; a failing pack is reported by name with the messages of the exception and of its inner
/// exceptions (<see cref="Describe"/>), and the next one still runs; the exit code stays 0.</para>
/// </remarks>
internal static class DemoDataPacks
{
    internal const string PacksSetting = "DemoData:Packs";

    internal const string MultisportPack = "multisport";

    internal const string TeamsPack = "teams";

    /// <summary>Seeds one pack and returns its summary; refused registrations go to <paramref name="error"/>.</summary>
    private delegate Task<string> PackSeeder(
        ZonarHubDbContext context,
        ServiceProvider services,
        DemoPackTarget target,
        TextWriter error,
        CancellationToken cancellationToken);

    /// <summary>Runs a pack's last step and returns its summary, or null when it did nothing.</summary>
    private delegate Task<string?> PackStep(
        ZonarHubDbContext context,
        ServiceProvider services,
        DemoPackTarget target,
        CancellationToken cancellationToken);

    /// <summary>A known pack.</summary>
    /// <param name="MarkedByTournaments">True when the pack's tournament keys are its idempotency marker (<see cref="MarkerPrefix"/>).</param>
    /// <param name="Then">The step run after the seeding, also when the marker skipped it; it keeps its own idempotency.</param>
    private sealed record Pack(PackSeeder Seed, bool MarkedByTournaments, PackStep Then);

    private static readonly Dictionary<string, Pack> Packs = new(StringComparer.Ordinal)
    {
        [MultisportPack] = new Pack(DemoMultisportPack.SeedAsync, MarkedByTournaments: true, DemoFutbolDraw.SeedAsync),
        [TeamsPack] = new Pack(DemoTeamsPack.SeedAsync, MarkedByTournaments: false, DemoFutbolDraw.SeedAsync),
    };

    /// <summary>The key prefix of every tournament the pack creates: its idempotency marker.</summary>
    internal static string MarkerPrefix(string pack) => $"demo-{pack}-";

    public static async Task RunAsync(
        ZonarHubDbContext context,
        IConfiguration configuration,
        TextWriter output,
        TextWriter error,
        CancellationToken cancellationToken)
    {
        var requested = (configuration[PacksSetting] ?? string.Empty)
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(pack => pack.ToLowerInvariant())
            .Distinct(StringComparer.Ordinal)
            .ToList();
        if (requested.Count == 0)
            return;

        var slug = configuration[DemoDataSeeder.TournamentSlugSetting]?.Trim();
        if (string.IsNullOrEmpty(slug))
        {
            await error.WriteLineAsync(
                $"Demo data packs skipped: {PacksSetting} needs {DemoDataSeeder.TournamentSlugSetting} to name the organization.");
            return;
        }

        foreach (var pack in requested)
        {
            if (!Packs.TryGetValue(pack, out var known))
            {
                await error.WriteLineAsync($"Demo data pack '{pack}' from {PacksSetting} is unknown; ignored.");
                continue;
            }

            await RunPackAsync(context, configuration, pack, known, slug, output, error, cancellationToken);
        }
    }

    private static async Task RunPackAsync(
        ZonarHubDbContext context,
        IConfiguration configuration,
        string pack,
        Pack known,
        string slug,
        TextWriter output,
        TextWriter error,
        CancellationToken cancellationToken)
    {
        try
        {
            var target = await context.Tournaments.AsNoTracking()
                .Where(t => t.PublicSlug == slug)
                .Select(t => new DemoPackTarget(t.Id, t.OrganizationId, t.SportId, t.GenderId, t.CategoryId))
                .FirstOrDefaultAsync(cancellationToken);
            if (target is null)
            {
                await error.WriteLineAsync(
                    $"Demo data pack '{pack}' skipped: no tournament has the public slug '{slug}' from {DemoDataSeeder.TournamentSlugSetting}.");
                return;
            }

            var prefix = MarkerPrefix(pack);
            var marked = known.MarkedByTournaments && await context.Tournaments.AsNoTracking().AnyAsync(
                t => t.OrganizationId == target.OrganizationId && t.Key != null && t.Key.StartsWith(prefix),
                cancellationToken);
            if (marked)
                await output.WriteLineAsync(
                    $"Demo data pack '{pack}': the organization of the tournament from {DemoDataSeeder.TournamentSlugSetting} already has it; nothing changed.");

            var actor = await DemoDataSeeder.FindActorAsync(context, configuration, cancellationToken);
            if (actor is null)
            {
                await error.WriteLineAsync(
                    $"Demo data pack '{pack}' skipped: no active system administrator exists to act as; set " +
                    $"{SystemAdminBootstrap.EmailSetting} so the bootstrap creates one.");
                return;
            }

            await using var services = DemoDataSeeder.BuildServices(configuration, actor.Value);
            if (!marked)
                await output.WriteLineAsync($"Demo data pack '{pack}': {await known.Seed(context, services, target, error, cancellationToken)}.");

            if (await known.Then(context, services, target, cancellationToken) is { } then)
                await output.WriteLineAsync($"Demo data pack '{pack}': {then}.");
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // The migrations already succeeded; a failed pack is reported without failing the deploy.
            await error.WriteLineAsync($"Demo data pack '{pack}' from {PacksSetting} failed: {Describe(exception)}");
        }
    }

    /// <summary>
    /// The message of <paramref name="exception"/> and those of its inner exceptions, joined by <c> ---&gt; </c>, so the
    /// line keeps the reason a wrapper hides: EF Core reports a refused write as "See the inner exception for details"
    /// and a failed connection as "likely due to a transient failure". A message equal to the one before it is skipped.
    /// </summary>
    internal static string Describe(Exception exception)
    {
        var messages = new List<string>();
        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (messages.Count == 0 || !string.Equals(messages[^1], current.Message, StringComparison.Ordinal))
                messages.Add(current.Message);
        }

        return string.Join(" ---> ", messages);
    }
}
