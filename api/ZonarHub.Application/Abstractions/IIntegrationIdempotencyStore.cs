namespace ZonarHub.Application.Abstractions;

/// <summary>
/// Idempotency records of the integration API writes (T2), per API key and <c>Idempotency-Key</c>. A write first
/// reserves its key (a pending record), then completes it with the response or releases it when it failed, so a retry
/// with the same key and body replays the stored response instead of writing again. Every decision on an existing
/// record follows <see cref="IdempotencyRules.Evaluate"/>.
/// </summary>
public interface IIntegrationIdempotencyStore
{
    /// <summary>
    /// Reserves the key, or reports why it cannot be: <see cref="IdempotencyOutcome.Replay"/> with the stored response,
    /// <see cref="IdempotencyOutcome.Mismatch"/> or <see cref="IdempotencyOutcome.InProgress"/>. Of two concurrent
    /// reservations of the same key only one is <see cref="IdempotencyOutcome.Reserved"/>.
    /// </summary>
    Task<IdempotencyReservation> ReserveAsync(IdempotencyRequest request, CancellationToken cancellationToken = default);

    /// <summary>Stores the response of the reserved key.</summary>
    Task CompleteAsync(Guid apiKeyId, string key, int statusCode, string responseJson, CancellationToken cancellationToken = default);

    /// <summary>Removes the reservation of a write that failed, so the key can be used again.</summary>
    Task ReleaseAsync(Guid apiKeyId, string key, CancellationToken cancellationToken = default);
}

/// <summary>A reservation request. Times are UTC.</summary>
/// <param name="RequestHash">Hash of the request (route values and body); a different hash under the same key is a mismatch.</param>
/// <param name="ExpiresAtUtc">Until when the record is kept; afterwards the key is free again.</param>
/// <param name="PendingStaleBeforeUtc">
/// A pending record created before this time belongs to a request that never finished (for example the process stopped)
/// and may be taken over by a retry with the same request.
/// </param>
public sealed record IdempotencyRequest(
    Guid ApiKeyId,
    string Key,
    string RequestHash,
    DateTime NowUtc,
    DateTime ExpiresAtUtc,
    DateTime PendingStaleBeforeUtc);

/// <summary>A stored idempotency record; <see cref="StatusCode"/> and <see cref="ResponseJson"/> are null while pending.</summary>
public sealed record IdempotencyRecord(
    Guid ApiKeyId,
    string Key,
    string RequestHash,
    int? StatusCode,
    string? ResponseJson,
    DateTime CreatedAtUtc,
    DateTime ExpiresAtUtc);

/// <summary>Outcome of <see cref="IIntegrationIdempotencyStore.ReserveAsync"/>.</summary>
public enum IdempotencyOutcome
{
    /// <summary>The caller owns the key and must complete or release it.</summary>
    Reserved = 1,

    /// <summary>The same request already completed: return its stored response.</summary>
    Replay = 2,

    /// <summary>The key was used with another request.</summary>
    Mismatch = 3,

    /// <summary>The same request is still being processed.</summary>
    InProgress = 4,
}

/// <summary>A reservation outcome; a replay carries the stored status code and response.</summary>
public sealed record IdempotencyReservation(IdempotencyOutcome Outcome, int? StatusCode = null, string? ResponseJson = null);

/// <summary>The single decision on an existing idempotency record, shared by every store.</summary>
public static class IdempotencyRules
{
    /// <summary>
    /// <see cref="IdempotencyOutcome.Reserved"/> when there is no record, it expired, or it is a stale pending record of
    /// the same request; otherwise a mismatch for another request, a replay of a completed one or in progress.
    /// </summary>
    public static IdempotencyReservation Evaluate(IdempotencyRecord? existing, IdempotencyRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (existing is null || existing.ExpiresAtUtc <= request.NowUtc)
            return new IdempotencyReservation(IdempotencyOutcome.Reserved);

        if (!string.Equals(existing.RequestHash, request.RequestHash, StringComparison.Ordinal))
            return new IdempotencyReservation(IdempotencyOutcome.Mismatch);

        if (existing.StatusCode is { } statusCode)
            return new IdempotencyReservation(IdempotencyOutcome.Replay, statusCode, existing.ResponseJson);

        return existing.CreatedAtUtc < request.PendingStaleBeforeUtc
            ? new IdempotencyReservation(IdempotencyOutcome.Reserved)
            : new IdempotencyReservation(IdempotencyOutcome.InProgress);
    }

    /// <summary>The pending record a reservation stores.</summary>
    public static IdempotencyRecord Pending(IdempotencyRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return new IdempotencyRecord(
            request.ApiKeyId, request.Key, request.RequestHash, null, null, request.NowUtc, request.ExpiresAtUtc);
    }
}
