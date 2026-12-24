using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using MediatR;
using ZonarHub.Application.Abstractions;
using ZonarHub.Application.Features.TournamentDraws;
using ZonarHub.Application.Features.TournamentDraws.Results;
using ZonarHub.Domain.Common;

namespace ZonarHub.Application.Features.Integrations;

/// <summary>
/// Records a match result from an integration (a WhatsApp bot, an audio transcription, ...) for a tournament of the
/// key's organization, idempotently per API key and <paramref name="IdempotencyKey"/>.
/// </summary>
public sealed record RecordIntegrationMatchResultCommand(
    IntegrationCaller Caller,
    Guid TournamentId,
    string MatchId,
    string? IdempotencyKey,
    IntegrationMatchResultBody Body) : IRequest<Result<IntegrationRecordedResult>>;

/// <remarks>
/// <para>Order: the <c>Idempotency-Key</c> (<see cref="IntegrationErrors.IdempotencyKeyRequired"/>,
/// <see cref="IntegrationErrors.IdempotencyKeyInvalid"/>), the source (<see cref="IntegrationErrors.SourceRequired"/>,
/// <see cref="IntegrationErrors.InvalidSourceChannel"/>, <see cref="IntegrationErrors.SourceTooLong"/>), the organization
/// rule (<see cref="IntegrationErrors.TournamentNotFound"/>), the idempotency record, then the same recording path as the
/// admin endpoint (<see cref="MatchResultRecorder"/>, every <c>draws.*</c> error unchanged), so the bracket progression,
/// the admin draw and the public pages all show the result. The result's origin is the API key, the source channel,
/// reference and reporter.</para>
/// <para>Idempotency: the request hash covers the tournament, the match and the whole body (source included). The first
/// request reserves the key, and its successful response is kept for <see cref="Retention"/>: the same key with the same
/// request replays that response without writing; with another request it is
/// <see cref="IntegrationErrors.IdempotencyKeyReused"/>; while the first is still running it is
/// <see cref="IntegrationErrors.IdempotencyInProgress"/>. A failed request releases the key, so it can be retried; a
/// reservation left by a request that never finished is taken over after <see cref="PendingTimeout"/>.</para>
/// </remarks>
public sealed class RecordIntegrationMatchResultHandler
    : IRequestHandler<RecordIntegrationMatchResultCommand, Result<IntegrationRecordedResult>>
{
    /// <summary>How long a completed request is replayed.</summary>
    public static readonly TimeSpan Retention = TimeSpan.FromHours(24);

    /// <summary>After how long an unfinished reservation may be taken over by the same request.</summary>
    public static readonly TimeSpan PendingTimeout = TimeSpan.FromMinutes(2);

    internal const int IdempotencyKeyMaxLength = 255;
    internal const int SourceTextMaxLength = 200;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly ITournamentAdminRepository _tournaments;
    private readonly MatchResultRecorder _recorder;
    private readonly IIntegrationIdempotencyStore _idempotency;
    private readonly IClock _clock;

    public RecordIntegrationMatchResultHandler(
        ITournamentAdminRepository tournaments,
        ITournamentDrawRepository draws,
        ICourtRepository courts,
        IComplexRepository complexes,
        IIntegrationIdempotencyStore idempotency,
        IClock clock)
    {
        _tournaments = tournaments;
        _recorder = new MatchResultRecorder(draws, courts, complexes);
        _idempotency = idempotency;
        _clock = clock;
    }

    public async Task<Result<IntegrationRecordedResult>> Handle(
        RecordIntegrationMatchResultCommand request,
        CancellationToken cancellationToken)
    {
        var key = request.IdempotencyKey;
        if (string.IsNullOrWhiteSpace(key))
            return Failure(IntegrationErrors.IdempotencyKeyRequired);
        if (key.Length > IdempotencyKeyMaxLength || key.Any(character => character is < '!' or > '~'))
            return Failure(IntegrationErrors.IdempotencyKeyInvalid);

        var source = request.Body.Source;
        if (source is null)
            return Failure(IntegrationErrors.SourceRequired);
        if (source.Channel is null || !MatchResultChannels.Integration.Contains(source.Channel))
            return Failure(IntegrationErrors.InvalidSourceChannel);
        if (source.Reference?.Length > SourceTextMaxLength || source.ReportedBy?.Length > SourceTextMaxLength)
            return Failure(IntegrationErrors.SourceTooLong);

        var tournament = await IntegrationMatches.LoadTournamentAsync(_tournaments, request.Caller, request.TournamentId, cancellationToken);
        if (tournament is null)
            return Failure(IntegrationErrors.TournamentNotFound);

        var now = _clock.UtcNow;
        var reservation = await _idempotency.ReserveAsync(
            new IdempotencyRequest(request.Caller.ApiKeyId, key, RequestHash(request), now, now + Retention, now - PendingTimeout),
            cancellationToken);
        switch (reservation.Outcome)
        {
            case IdempotencyOutcome.Replay:
                return Result.Success(new IntegrationRecordedResult(
                    JsonSerializer.Deserialize<IntegrationMatchResultResponse>(reservation.ResponseJson!, Json)!, Replayed: true));
            case IdempotencyOutcome.Mismatch:
                return Failure(IntegrationErrors.IdempotencyKeyReused);
            case IdempotencyOutcome.InProgress:
                return Failure(IntegrationErrors.IdempotencyInProgress);
        }

        Result<RecordedMatchResult> recorded;
        try
        {
            recorded = await _recorder.RecordAsync(
                tournament,
                request.MatchId,
                request.Body.ToResultBody(),
                new MatchResultOrigin(source.Channel, null, request.Caller.ApiKeyId, source.Reference, source.ReportedBy),
                cancellationToken);
        }
        catch
        {
            await _idempotency.ReleaseAsync(request.Caller.ApiKeyId, key, CancellationToken.None);
            throw;
        }

        if (recorded.IsFailure)
        {
            await _idempotency.ReleaseAsync(request.Caller.ApiKeyId, key, CancellationToken.None);
            return Failure(recorded.Error);
        }

        var draw = TournamentDrawScope.ToAdminResponse(recorded.Value.Draw, recorded.Value.Results);
        var matches = IntegrationMatches.Playable(draw).Select(entry => entry.Match).ToDictionary(match => match.MatchId);
        var next = draw.Phases.SelectMany(phase => phase.Rounds).SelectMany(round => round.Matches)
            .Single(match => match.Id == request.MatchId)
            .WinnerAdvancesTo;
        var response = new IntegrationMatchResultResponse(
            matches[request.MatchId],
            next is not null ? matches.GetValueOrDefault(next) : null);

        await _idempotency.CompleteAsync(
            request.Caller.ApiKeyId, key, 200, JsonSerializer.Serialize(response, Json), CancellationToken.None);
        return Result.Success(new IntegrationRecordedResult(response, Replayed: false));
    }

    /// <summary>
    /// Lowercase hexadecimal SHA-256 of the request: the tournament, the match and the body as JSON, so formatting and
    /// property order of the sent JSON do not matter but any value does.
    /// </summary>
    public static string RequestHash(RecordIntegrationMatchResultCommand request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var canonical = JsonSerializer.Serialize(new { request.TournamentId, request.MatchId, request.Body }, Json);
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(canonical)));
    }

    private static Result<IntegrationRecordedResult> Failure(Error error) => Result.Failure<IntegrationRecordedResult>(error);
}
