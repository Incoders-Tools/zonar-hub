namespace ZonarHub.Infrastructure.Persistence.Relational.Rows;

/// <summary>
/// Row of <c>integration_idempotency_records</c>: the request hash and response of an integration API write per API key
/// and <c>Idempotency-Key</c>; <see cref="StatusCode"/> and <see cref="ResponseJson"/> are null while the write runs.
/// </summary>
public sealed class IntegrationIdempotencyRecordRow
{
    public Guid ApiKeyId { get; set; }

    public string IdempotencyKey { get; set; } = string.Empty;

    public string RequestHash { get; set; } = string.Empty;

    public int? StatusCode { get; set; }

    public string? ResponseJson { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    public DateTime ExpiresAtUtc { get; set; }
}
