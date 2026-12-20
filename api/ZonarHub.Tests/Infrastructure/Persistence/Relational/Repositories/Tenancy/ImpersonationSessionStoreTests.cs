using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using ZonarHub.Application.Abstractions;
using ZonarHub.Infrastructure.Persistence.Relational;
using ZonarHub.Infrastructure.Persistence.Relational.Repositories.Tenancy;
using static ZonarHub.Tests.Infrastructure.Persistence.Relational.Repositories.Tenancy.TenancyData;

namespace ZonarHub.Tests.Infrastructure.Persistence.Relational.Repositories.Tenancy;

[Collection(PostgreSqlCollection.Name)]
public sealed class ImpersonationSessionStoreTests(PostgreSqlFixture fixture) : IAsyncLifetime
{
    private TenancyTestHost _host = null!;

    public async Task InitializeAsync() => _host = await TenancyTestHost.CreateAsync(fixture, GetType());

    public async Task DisposeAsync() => await _host.DisposeAsync();

    [Fact]
    public async Task Create_StoresTheSessionImmediately_WithoutCommittingTheRequestsTrackedChanges()
    {
        var session = Session(expiresIn: TimeSpan.FromMinutes(30)) with { Reason = "support" };
        var pendingTenant = TenantRow();
        using var scope = _host.NewScope();
        scope.Context.Tenants.Add(pendingTenant);

        var id = await scope.Get<IImpersonationSessionStore>().CreateAsync(session);

        Assert.Equal(session.Id, id);
        var stored = await _host.QueryAsync(c => c.ImpersonationSessions.SingleAsync(s => s.Id == id));
        Assert.Equal(session.RealUserId, stored.RealUserId);
        Assert.Equal(session.TargetUserId, stored.TargetUserId);
        Assert.Equal(session.StartedAt.UtcDateTime, stored.StartedAt);
        Assert.Equal(session.ExpiresAt.UtcDateTime, stored.ExpiresAt);
        Assert.Null(stored.RevokedAt);
        Assert.Equal(session.TenantId, stored.TenantId);
        Assert.Equal("support", stored.Reason);
        Assert.False(await _host.QueryAsync(c => c.Tenants.AnyAsync(t => t.Id == pendingTenant.Id)));
    }

    [Fact]
    public async Task Create_ConvertsOffsetTimesToUtc()
    {
        var started = new DateTimeOffset(2026, 12, 19, 9, 0, 0, TimeSpan.FromHours(-3));
        var session = Session(expiresIn: TimeSpan.FromHours(1)) with { StartedAt = started, ExpiresAt = started.AddHours(1) };
        using var scope = _host.NewScope();

        await scope.Get<IImpersonationSessionStore>().CreateAsync(session);

        var stored = await _host.QueryAsync(c => c.ImpersonationSessions.SingleAsync(s => s.Id == session.Id));
        Assert.Equal(TenancyTestHost.Now, stored.StartedAt);
        Assert.Equal(TenancyTestHost.Now.AddHours(1), stored.ExpiresAt);
    }

    [Fact]
    public async Task IsActive_IsTrueOnlyWhileNotRevokedAndBeforeExpiryByTheApiClock()
    {
        var session = await CreateAsync(Session(expiresIn: TimeSpan.FromMinutes(10)));
        using var scope = _host.NewScope();
        var store = scope.Get<IImpersonationSessionStore>();

        Assert.True(await store.IsActiveAsync(session.Id));
        Assert.False(await store.IsActiveAsync(Guid.NewGuid()));

        _host.Clock.UtcNow = TenancyTestHost.Now.AddMinutes(10);
        Assert.False(await store.IsActiveAsync(session.Id));

        _host.Clock.UtcNow = TenancyTestHost.Now.AddMinutes(9);
        Assert.True(await store.IsActiveAsync(session.Id));

        await store.RevokeAsync(session.Id, TenancyTestHost.Now.AddMinutes(1));
        Assert.False(await store.IsActiveAsync(session.Id));
    }

    [Fact]
    public async Task Revoke_SetsRevokedAtImmediately_AndIgnoresUnknownSessions()
    {
        var session = await CreateAsync(Session(expiresIn: TimeSpan.FromMinutes(10)));
        var revokedAt = new DateTimeOffset(TenancyTestHost.Now.AddMinutes(2)).ToOffset(TimeSpan.FromHours(2));
        using var scope = _host.NewScope();
        var store = scope.Get<IImpersonationSessionStore>();

        await store.RevokeAsync(session.Id, revokedAt);
        await store.RevokeAsync(Guid.NewGuid(), revokedAt);

        Assert.Equal(
            TenancyTestHost.Now.AddMinutes(2),
            await _host.QueryAsync(c => c.ImpersonationSessions.Where(s => s.Id == session.Id).Select(s => s.RevokedAt).SingleAsync()));
    }

    [Fact]
    public async Task GetActiveByRealUser_ReturnsTheActiveSessionAsUtcRecord_OrNull()
    {
        var realUser = Guid.NewGuid();
        var expired = await CreateAsync(Session(realUser, TimeSpan.FromMinutes(-1)));
        var revoked = await CreateAsync(Session(realUser, TimeSpan.FromMinutes(30)));
        var active = await CreateAsync(Session(realUser, TimeSpan.FromMinutes(30)) with { Reason = "audit" });
        using var scope = _host.NewScope();
        var store = scope.Get<IImpersonationSessionStore>();
        await store.RevokeAsync(revoked.Id, TenancyTestHost.Now);

        var found = await store.GetActiveByRealUserAsync(realUser);

        Assert.Equal(active, found);
        Assert.Equal(TimeSpan.Zero, found!.StartedAt.Offset);
        Assert.NotEqual(expired.Id, found.Id);
        Assert.Null(await store.GetActiveByRealUserAsync(Guid.NewGuid()));
    }

    [Fact]
    public async Task GetActiveByRealUser_PrefersTheLatestStartedSession()
    {
        var realUser = Guid.NewGuid();
        await CreateAsync(Session(realUser, TimeSpan.FromMinutes(30)) with { StartedAt = new DateTimeOffset(TenancyTestHost.Now.AddMinutes(-5)) });
        var latest = await CreateAsync(Session(realUser, TimeSpan.FromMinutes(30)));
        using var scope = _host.NewScope();

        Assert.Equal(latest.Id, (await scope.Get<IImpersonationSessionStore>().GetActiveByRealUserAsync(realUser))!.Id);
    }

    [Fact]
    public async Task WriteAudit_StoresTheRowImmediately_WithoutCommittingTheRequestsTrackedChanges()
    {
        var session = await CreateAsync(Session(expiresIn: TimeSpan.FromMinutes(30)));
        var audit = Audit(session.Id) with { OccurredAt = new DateTimeOffset(TenancyTestHost.Now).ToOffset(TimeSpan.FromHours(-3)) };
        var pendingTenant = TenantRow();
        using var scope = _host.NewScope();
        scope.Context.Tenants.Add(pendingTenant);

        await scope.Get<IImpersonationSessionStore>().WriteAuditAsync(audit);

        var stored = await _host.QueryAsync(c => c.ImpersonationAudit.SingleAsync(a => a.Id == audit.Id));
        Assert.Equal(session.Id, stored.SessionId);
        Assert.Equal(audit.RealUserId, stored.RealUserId);
        Assert.Equal(audit.EffectiveUserId, stored.EffectiveUserId);
        Assert.Equal("POST", stored.Method);
        Assert.Equal("/api/admin/users", stored.Path);
        Assert.Equal(201, stored.Status);
        Assert.Equal("10.0.0.1", stored.Ip);
        Assert.Equal("agent", stored.UserAgent);
        Assert.Equal(TenancyTestHost.Now, stored.OccurredAt);
        Assert.Equal("request", stored.EventType);
        Assert.False(await _host.QueryAsync(c => c.Tenants.AnyAsync(t => t.Id == pendingTenant.Id)));
    }

    [Fact]
    public async Task WriteAudit_WhenTheStoreRefusesTheRow_LogsAndDoesNotThrow()
    {
        var logger = new RecordingLogger();
        using var scope = _host.NewScope();
        var store = new ImpersonationSessionStore(
            scope.Context, scope.Get<DbContextOptions<ZonarHubDbContext>>(), _host.Clock, logger);
        var audit = Audit(sessionId: Guid.NewGuid()) with { EventType = "session_started" };

        await store.WriteAuditAsync(audit);

        var entry = Assert.Single(logger.Entries);
        Assert.Equal(LogLevel.Error, entry.Level);
        Assert.IsType<DbUpdateException>(entry.Exception);
        Assert.Contains("event=session_started", entry.Message, StringComparison.Ordinal);
        Assert.Contains($"session={audit.SessionId}", entry.Message, StringComparison.Ordinal);
        Assert.False(await _host.QueryAsync(c => c.ImpersonationAudit.AnyAsync(a => a.Id == audit.Id)));
    }

    private async Task<ImpersonationSessionRecord> CreateAsync(ImpersonationSessionRecord session)
    {
        using var scope = _host.NewScope();
        await scope.Get<IImpersonationSessionStore>().CreateAsync(session);
        return session;
    }

    private static ImpersonationSessionRecord Session(Guid? realUserId = null, TimeSpan expiresIn = default) => new(
        Guid.NewGuid(),
        realUserId ?? Guid.NewGuid(),
        Guid.NewGuid(),
        new DateTimeOffset(TenancyTestHost.Now),
        new DateTimeOffset(TenancyTestHost.Now + expiresIn),
        null,
        Guid.NewGuid(),
        null);

    private static ImpersonationAuditRecord Audit(Guid sessionId) => new(
        Guid.NewGuid(),
        sessionId,
        Guid.NewGuid(),
        Guid.NewGuid(),
        "POST",
        "/api/admin/users",
        201,
        "10.0.0.1",
        "agent",
        new DateTimeOffset(TenancyTestHost.Now),
        "request");

    private sealed class RecordingLogger : ILogger<ImpersonationSessionStore>
    {
        public List<(LogLevel Level, Exception? Exception, string Message)> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Entries.Add((logLevel, exception, formatter(state, exception)));
    }
}
