using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using ZonarHub.Application.Abstractions;
using ZonarHub.Infrastructure.Persistence.Relational.Rows;

namespace ZonarHub.Infrastructure.Persistence.Relational.Repositories.Tenancy;

/// <summary>
/// <see cref="IImpersonationSessionStore"/> over <c>impersonation_sessions</c> and <c>impersonation_audit</c>.
/// Every write is stored immediately and on its own, outside the request's unit of work: inserts go through a
/// short-lived context and the revoke through a set-based update, so neither commits nor discards the request's
/// tracked changes. A session is active while <c>revoked_at</c> is null and <c>expires_at</c> is later than
/// <see cref="IClock.UtcNow"/>.
/// </summary>
internal sealed class ImpersonationSessionStore(
    ZonarHubDbContext context,
    DbContextOptions<ZonarHubDbContext> options,
    IClock clock,
    ILogger<ImpersonationSessionStore> logger) : IImpersonationSessionStore
{
    public Task<bool> IsActiveAsync(Guid sessionId, CancellationToken cancellationToken = default)
    {
        var now = clock.UtcNow;
        return context.ImpersonationSessions.AnyAsync(
            s => s.Id == sessionId && s.RevokedAt == null && s.ExpiresAt > now,
            cancellationToken);
    }

    public async Task<Guid> CreateAsync(ImpersonationSessionRecord record, CancellationToken cancellationToken = default)
    {
        await using var isolated = new ZonarHubDbContext(options);
        isolated.ImpersonationSessions.Add(new ImpersonationSessionRow
        {
            Id = record.Id,
            RealUserId = record.RealUserId,
            TargetUserId = record.TargetUserId,
            StartedAt = record.StartedAt.UtcDateTime,
            ExpiresAt = record.ExpiresAt.UtcDateTime,
            TenantId = record.TenantId,
            Reason = record.Reason,
        });
        await isolated.SaveChangesAsync(cancellationToken);

        return record.Id;
    }

    /// <summary>
    /// Sets <c>revoked_at</c> on the session; an unknown session changes nothing.
    /// </summary>
    public Task RevokeAsync(Guid sessionId, DateTimeOffset revokedAt, CancellationToken cancellationToken = default)
    {
        var revokedAtUtc = revokedAt.UtcDateTime;
        return context.ImpersonationSessions
            .Where(s => s.Id == sessionId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(s => s.RevokedAt, revokedAtUtc), cancellationToken);
    }

    public async Task<ImpersonationSessionRecord?> GetActiveByRealUserAsync(
        Guid realUserId,
        CancellationToken cancellationToken = default)
    {
        var now = clock.UtcNow;
        var row = await context.ImpersonationSessions.AsNoTracking()
            .Where(s => s.RealUserId == realUserId && s.RevokedAt == null && s.ExpiresAt > now)
            .OrderByDescending(s => s.StartedAt)
            .FirstOrDefaultAsync(cancellationToken);

        return row is null ? null : ToRecord(row);
    }

    /// <summary>
    /// Appends the audit row; a failure is logged and never thrown.
    /// </summary>
    public async Task WriteAuditAsync(ImpersonationAuditRecord record, CancellationToken cancellationToken = default)
    {
        try
        {
            await using var isolated = new ZonarHubDbContext(options);
            isolated.ImpersonationAudit.Add(new ImpersonationAuditRow
            {
                Id = record.Id,
                SessionId = record.SessionId,
                RealUserId = record.RealUserId,
                EffectiveUserId = record.EffectiveUserId,
                Method = record.Method,
                Path = record.Path,
                Status = record.Status,
                Ip = record.Ip,
                UserAgent = record.UserAgent,
                OccurredAt = record.OccurredAt.UtcDateTime,
                EventType = record.EventType,
            });
            await isolated.SaveChangesAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogError(ex,
                "Failed to write impersonation audit row (event={EventType}, session={SessionId}). " +
                "The request itself is NOT affected.",
                record.EventType, record.SessionId);
            // Non-throwing by contract (REQ-AUD-009).
        }
    }

    private static ImpersonationSessionRecord ToRecord(ImpersonationSessionRow row) => new(
        Id: row.Id,
        RealUserId: row.RealUserId,
        TargetUserId: row.TargetUserId,
        StartedAt: AsUtc(row.StartedAt),
        ExpiresAt: AsUtc(row.ExpiresAt),
        RevokedAt: null, // only sessions that are not revoked are read
        TenantId: row.TenantId,
        Reason: row.Reason);

    private static DateTimeOffset AsUtc(DateTime value) =>
        new(DateTime.SpecifyKind(value, DateTimeKind.Utc));
}
