using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using ZonarHub.Domain.Draws;
using ZonarHub.Domain.Draws.Results;
using ZonarHub.Application.Abstractions;
using ZonarHub.Infrastructure.Persistence.Relational;
using ZonarHub.Infrastructure.Persistence.Relational.PostgreSql;
using ZonarHub.Infrastructure.Persistence.Relational.Repositories.Draws;
using ZonarHub.Infrastructure.Persistence.Relational.Rows;
using ZonarHub.Tests.Common;
using static ZonarHub.Tests.Domain.Draws.DrawTestData;

namespace ZonarHub.Tests.Infrastructure.Persistence.Relational.Repositories.Draws;

/// <summary>
/// A test class's PostgreSQL database for the draw repository: repositories over their own contexts (one per
/// simulated request), a shared clock, seeded tournaments and direct row access. Disposes every context it opened.
/// </summary>
internal sealed class DrawStore(string connectionString) : IAsyncDisposable
{
    internal static readonly DateTime Now = new(2026, 11, 1, 12, 0, 0, DateTimeKind.Utc);

    private readonly List<ZonarHubDbContext> _contexts = [];

    public TestClock Clock { get; } = new(Now);

    public static async Task<DrawStore> CreateAsync(PostgreSqlFixture fixture, Type testClass) =>
        new(await fixture.DatabaseForAsync(testClass));

    /// <summary>A repository over a new context, optionally with interceptors or another error classifier.</summary>
    public TournamentDrawRepository Repository(
        IDatabaseErrorClassifier? classifier = null,
        params IInterceptor[] interceptors) =>
        Repository(Context(interceptors), classifier);

    public TournamentDrawRepository Repository(ZonarHubDbContext context, IDatabaseErrorClassifier? classifier = null) =>
        new(context, classifier ?? new NpgsqlDatabaseErrorClassifier(), Clock);

    public ZonarHubDbContext Context(params IInterceptor[] interceptors)
    {
        var options = new DbContextOptionsBuilder<ZonarHubDbContext>();
        new PostgreSqlProvider().Configure(options, connectionString);
        if (interceptors.Length > 0)
            options.AddInterceptors(interceptors);

        var context = new ZonarHubDbContext(options.Options);
        _contexts.Add(context);
        return context;
    }

    /// <summary>A new organization and tournament the draw can belong to.</summary>
    public async Task<(Guid TournamentId, Guid OrganizationId)> AddTournamentAsync()
    {
        var organization = TestRows.Organization();
        var tournament = TestRows.Tournament(organization.Id, []);
        await using var context = NewUntrackedContext();
        context.AddRange(organization, tournament);
        await context.SaveChangesAsync();
        return (tournament.Id, organization.Id);
    }

    /// <summary>A court of a new complex of the organization.</summary>
    public async Task<Guid> AddCourtAsync(Guid organizationId)
    {
        var complex = new ComplexRow
        {
            Id = Guid.NewGuid(), OrganizationId = organizationId, Name = "Complex", Address = "Street 1",
            IsActive = true, CreatedAtUtc = Now, UpdatedAtUtc = Now,
        };
        var court = TestRows.Court(complex.Id);
        await using var context = NewUntrackedContext();
        context.AddRange(complex, court);
        await context.SaveChangesAsync();
        return court.Id;
    }

    /// <summary>Inserts rows as they are, bypassing the repository (stored values outside the contract).</summary>
    public async Task InsertAsync(params object[] rows)
    {
        await using var context = NewUntrackedContext();
        context.AddRange(rows);
        await context.SaveChangesAsync();
    }

    public async Task<TournamentDrawRow?> DrawRowAsync(Guid tournamentId)
    {
        await using var context = NewUntrackedContext();
        return await context.TournamentDraws.AsNoTracking().SingleOrDefaultAsync(draw => draw.TournamentId == tournamentId);
    }

    public async Task<List<TournamentDrawMatchResultRow>> ResultRowsAsync(Guid drawId)
    {
        await using var context = NewUntrackedContext();
        return await context.TournamentDrawMatchResults.AsNoTracking()
            .Where(result => result.DrawId == drawId)
            .OrderBy(result => result.MatchId)
            .ToListAsync();
    }

    public static TournamentDrawDraft Draft(Guid tournamentId, Guid organizationId, Draw structure) => new(
        tournamentId,
        organizationId,
        new DrawRequest(
            structure.Format,
            structure.ParticipationFormat,
            structure.Participants,
            new RandomizationPolicy(structure.RandomizationMode, null),
            new DrawOptions(Knockout: new KnockoutOptions(true))),
        new ScoringRules(3, thirdSetSuperTiebreak: false),
        structure);

    /// <summary>A knockout of four participants: matches <c>KO-R1-M1</c>, <c>KO-R1-M2</c> and <c>KO-R2-M1</c>.</summary>
    public static Draw Knockout4(ulong seed = 7) => Generate(SingleElimination(
        Participants(4),
        RandomizationPolicy.Seeded(seed),
        participationFormat: ParticipationFormat.Pair));

    /// <summary>Two groups of two feeding a knockout: group matches under <c>G</c>, the final under <c>KO</c>.</summary>
    public static Draw GroupsThenKnockout(ulong seed = 9) =>
        Generate(Groups(Participants(4), RandomizationPolicy.Seeded(seed), groupCount: 2, qualifiers: 1));

    public static MatchResult Decided(string matchId) => new(
        matchId,
        MatchStatus.Completed,
        [new SetScore(6, 4), new SetScore(6, 4)],
        MatchSide.Home);

    public static MatchResult InProgress(string matchId) => new(matchId, MatchStatus.InProgress, [new SetScore(3, 2)]);

    public static MatchResult ScheduledAt(string matchId, string? courtName = null) => new(
        matchId,
        MatchStatus.Scheduled,
        courtName: courtName,
        scheduledAtUtc: new DateTime(2026, 11, 2, 9, 0, 0, DateTimeKind.Utc));

    public async ValueTask DisposeAsync()
    {
        foreach (var context in _contexts)
            await context.DisposeAsync();
    }

    private ZonarHubDbContext NewUntrackedContext() => PostgreSqlFixture.CreateContext(connectionString);
}

/// <summary>Runs <paramref name="concurrentWrite"/> once, right before the intercepted context stores its change.</summary>
internal sealed class BeforeSaveInterceptor(Func<Task> concurrentWrite) : SaveChangesInterceptor
{
    private bool _done;

    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        if (!_done)
        {
            _done = true;
            await concurrentWrite();
        }

        return result;
    }
}

/// <summary>Classifies every failure as the given error, to drive the repository's conflict mapping.</summary>
internal sealed class FixedClassifier(DatabaseError error) : IDatabaseErrorClassifier
{
    public DatabaseError Classify(Exception exception) => error;
}
