using Microsoft.EntityFrameworkCore;
using ZonarHub.Application.Abstractions;
using ZonarHub.Infrastructure.Persistence.Relational.Repositories.Registrations;
using ZonarHub.Infrastructure.Persistence.Relational.Rows;

namespace ZonarHub.Infrastructure.Persistence.Relational.Repositories.Integrations;

/// <summary>
/// EF Core store of <c>integration_idempotency_records</c> (T2). The primary key (API key, idempotency key) makes the
/// reservation atomic: of two concurrent inserts one meets <c>pk_integration_idempotency_records</c> and reads the
/// winner's record instead. Replacing an expired record or taking over a stale pending one is an update guarded by the
/// creation time that was read, so only one taker succeeds. Each reservation also deletes the API key's other expired
/// records. Every decision follows <see cref="IdempotencyRules.Evaluate"/>.
/// </summary>
internal sealed class IntegrationIdempotencyStore(ZonarHubDbContext context, IDatabaseErrorClassifier errors)
    : IIntegrationIdempotencyStore
{
    private const string PrimaryKey = "pk_integration_idempotency_records";

    public async Task<IdempotencyReservation> ReserveAsync(IdempotencyRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        await context.IntegrationIdempotencyRecords
            .Where(row => row.ApiKeyId == request.ApiKeyId && row.IdempotencyKey != request.Key && row.ExpiresAtUtc <= request.NowUtc)
            .ExecuteDeleteAsync(cancellationToken);

        var existing = await FindAsync(request.ApiKeyId, request.Key, cancellationToken);
        var decision = IdempotencyRules.Evaluate(existing is null ? null : ToRecord(existing), request);
        if (decision.Outcome != IdempotencyOutcome.Reserved)
            return decision;

        var pending = IdempotencyRules.Pending(request);
        if (existing is null)
            return await InsertAsync(pending, request, cancellationToken);

        var replaced = await context.IntegrationIdempotencyRecords
            .Where(row => row.ApiKeyId == request.ApiKeyId && row.IdempotencyKey == request.Key && row.CreatedAtUtc == existing.CreatedAtUtc)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(row => row.RequestHash, pending.RequestHash)
                    .SetProperty(row => row.StatusCode, (int?)null)
                    .SetProperty(row => row.ResponseJson, (string?)null)
                    .SetProperty(row => row.CreatedAtUtc, pending.CreatedAtUtc)
                    .SetProperty(row => row.ExpiresAtUtc, pending.ExpiresAtUtc),
                cancellationToken);
        return replaced == 1 ? decision : await ReevaluateAsync(request, cancellationToken);
    }

    public Task CompleteAsync(Guid apiKeyId, string key, int statusCode, string responseJson, CancellationToken cancellationToken = default) =>
        context.IntegrationIdempotencyRecords
            .Where(row => row.ApiKeyId == apiKeyId && row.IdempotencyKey == key)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(row => row.StatusCode, statusCode)
                    .SetProperty(row => row.ResponseJson, responseJson),
                cancellationToken);

    public Task ReleaseAsync(Guid apiKeyId, string key, CancellationToken cancellationToken = default) =>
        context.IntegrationIdempotencyRecords
            .Where(row => row.ApiKeyId == apiKeyId && row.IdempotencyKey == key && row.StatusCode == null)
            .ExecuteDeleteAsync(cancellationToken);

    private async Task<IdempotencyReservation> InsertAsync(
        IdempotencyRecord pending,
        IdempotencyRequest request,
        CancellationToken cancellationToken)
    {
        context.IntegrationIdempotencyRecords.Add(new IntegrationIdempotencyRecordRow
        {
            ApiKeyId = pending.ApiKeyId,
            IdempotencyKey = pending.Key,
            RequestHash = pending.RequestHash,
            CreatedAtUtc = pending.CreatedAtUtc,
            ExpiresAtUtc = pending.ExpiresAtUtc,
        });
        try
        {
            await context.SaveChangesAsync(cancellationToken);
            return new IdempotencyReservation(IdempotencyOutcome.Reserved);
        }
        catch (DbUpdateException exception) when (
            errors.Classify(exception) is { Kind: DatabaseErrorKind.UniqueViolation, ConstraintName: PrimaryKey })
        {
            context.DetachAll<IntegrationIdempotencyRecordRow>();
            return await ReevaluateAsync(request, cancellationToken);
        }
        finally
        {
            context.DetachAll<IntegrationIdempotencyRecordRow>();
        }
    }

    /// <summary>
    /// The decision after losing a race to another reservation of the key: the winner's record decides; when it would
    /// let this request reserve again, the winner is still treated as running.
    /// </summary>
    private async Task<IdempotencyReservation> ReevaluateAsync(IdempotencyRequest request, CancellationToken cancellationToken)
    {
        var winner = await FindAsync(request.ApiKeyId, request.Key, cancellationToken);
        var decision = IdempotencyRules.Evaluate(winner is null ? null : ToRecord(winner), request);
        return decision.Outcome == IdempotencyOutcome.Reserved
            ? new IdempotencyReservation(IdempotencyOutcome.InProgress)
            : decision;
    }

    private Task<IntegrationIdempotencyRecordRow?> FindAsync(Guid apiKeyId, string key, CancellationToken cancellationToken) =>
        context.IntegrationIdempotencyRecords.AsNoTracking()
            .FirstOrDefaultAsync(row => row.ApiKeyId == apiKeyId && row.IdempotencyKey == key, cancellationToken);

    private static IdempotencyRecord ToRecord(IntegrationIdempotencyRecordRow row) => new(
        row.ApiKeyId,
        row.IdempotencyKey,
        row.RequestHash,
        row.StatusCode,
        row.ResponseJson,
        DateTime.SpecifyKind(row.CreatedAtUtc, DateTimeKind.Utc),
        DateTime.SpecifyKind(row.ExpiresAtUtc, DateTimeKind.Utc));
}
