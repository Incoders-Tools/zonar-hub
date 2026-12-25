using System.Text.Json.Serialization;
using ZonarHub.Application.Features.TournamentDraws;
using ZonarHub.Domain.Common;

namespace ZonarHub.Application.Features.Integrations;

/// <summary>The authenticated API key a request of the integration API acts as; everything is limited to its organization.</summary>
public sealed record IntegrationCaller(Guid ApiKeyId, Guid OrganizationId);

/// <summary>
/// Errors of the integration API (T2): codes <c>integrations.{name}</c>, message keys <c>integrations.errors.{name}</c>.
/// Draw and result errors keep their codes (<c>draws.*</c>, <c>draws.results.*</c>).
/// </summary>
public static class IntegrationErrors
{
    /// <summary>The tournament does not exist or belongs to another organization (never told apart).</summary>
    public static readonly Error TournamentNotFound =
        Error.NotFound("integrations.tournament_not_found", "integrations.errors.tournament_not_found");

    /// <summary>A <c>status</c> query value outside the endpoint's set.</summary>
    public static readonly Error InvalidStatusFilter =
        Error.Validation("integrations.invalid_status_filter", "integrations.errors.invalid_status_filter");

    public static readonly Error IdempotencyKeyRequired =
        Error.Validation("integrations.idempotency_key_required", "integrations.errors.idempotency_key_required");

    /// <summary>The key is longer than 255 characters or has characters other than printable ASCII without spaces.</summary>
    public static readonly Error IdempotencyKeyInvalid =
        Error.Validation("integrations.idempotency_key_invalid", "integrations.errors.idempotency_key_invalid");

    /// <summary>The key was already used by this API key with another request (route or body) in the last 24 hours.</summary>
    public static readonly Error IdempotencyKeyReused =
        Error.Conflict("integrations.idempotency_key_reused", "integrations.errors.idempotency_key_reused");

    /// <summary>A request with the same key and body is still being processed; retry later.</summary>
    public static readonly Error IdempotencyInProgress =
        Error.Conflict("integrations.idempotency_in_progress", "integrations.errors.idempotency_in_progress");

    public static readonly Error SourceRequired =
        Error.Validation("integrations.source_required", "integrations.errors.source_required");

    /// <summary>The source channel is not <c>whatsapp</c>, <c>api</c>, <c>audio</c> or <c>other</c>.</summary>
    public static readonly Error InvalidSourceChannel =
        Error.Validation("integrations.invalid_source_channel", "integrations.errors.invalid_source_channel");

    /// <summary>The source reference or reporter is longer than 200 characters.</summary>
    public static readonly Error SourceTooLong =
        Error.Validation("integrations.source_too_long", "integrations.errors.source_too_long");
}

/// <summary>A tournament of the key's organization.</summary>
/// <param name="Status">Tournament status key (<c>upcoming</c>, <c>in_progress</c>, <c>finished</c>, <c>cancelled</c>) or null.</param>
/// <param name="Sport">Sport key (e.g. <c>padel</c>), or null when the sport is unknown.</param>
/// <param name="Modality">Modality key (e.g. <c>doubles</c>), or null when none is set.</param>
public sealed record IntegrationTournamentResponse(
    Guid Id,
    string Name,
    DateOnly StartDate,
    DateOnly EndDate,
    string? Status,
    string? Sport,
    string? Modality);

/// <summary>Tournaments ordered by start date, then name.</summary>
public sealed record IntegrationTournamentListResponse(IReadOnlyList<IntegrationTournamentResponse> Items);

/// <summary>A playable match of the draw (byes are never listed).</summary>
/// <param name="MatchId">Id to record the result with (e.g. <c>KO-R1-M1</c>).</param>
/// <param name="RoundName">Round localization key: <c>final</c>, <c>semifinal</c>, <c>quarterfinal</c>, <c>matchday</c>, ...</param>
/// <param name="RoundOrder">1-based order of the round across the whole draw (phases in order, then rounds).</param>
/// <param name="Position">Number of the match within its round (within its group for a group stage).</param>
/// <param name="Participants">The known participants: home first, then away; a side still to be decided is absent.</param>
/// <param name="Status"><c>played</c> (completed, a goals draw included, walkover or retired) or <c>pending</c>.</param>
/// <param name="Result">The stored result, or null when none was recorded.</param>
public sealed record IntegrationMatchResponse(
    string MatchId,
    string RoundName,
    int RoundOrder,
    int Position,
    IReadOnlyList<IntegrationMatchParticipantResponse> Participants,
    string Status,
    DrawMatchResultResponse? Result);

/// <summary>A participant of a match.</summary>
/// <param name="Side"><c>home</c> or <c>away</c>: the side a result's <c>winnerSide</c> refers to.</param>
/// <param name="Name">Display name of the pair, team or player.</param>
/// <param name="SeedRank">Seed rank, or null when unseeded.</param>
public sealed record IntegrationMatchParticipantResponse(string Side, string Name, int? SeedRank);

/// <summary>Matches in draw order.</summary>
public sealed record IntegrationMatchListResponse(IReadOnlyList<IntegrationMatchResponse> Items);

/// <summary>
/// Body of <c>PUT /api/integrations/v1/tournaments/{tournamentId}/matches/{matchId}/result</c>: the admin result body
/// (<see cref="MatchResultBody"/>, goals and penalties included) plus its <see cref="Source"/>.
/// </summary>
/// <param name="Goals">Goals of a goals draw, as in the admin body.</param>
/// <param name="Penalties">Penalties of a level knockout match of a goals draw, as in the admin body.</param>
/// <remarks>
/// <see cref="Goals"/> and <see cref="Penalties"/> are left out of the serialized body when null, so the idempotency
/// hash of a sets body is the one it had before they existed.
/// </remarks>
public sealed record IntegrationMatchResultBody(
    string? Status,
    IReadOnlyList<SetScoreBody?>? Sets,
    string? WinnerSide,
    Guid? CourtId = null,
    string? CourtName = null,
    DateTimeOffset? ScheduledAt = null,
    DateTimeOffset? StartedAt = null,
    DateTimeOffset? FinishedAt = null,
    IntegrationResultSourceBody? Source = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] GoalScoreBody? Goals = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] GoalScoreBody? Penalties = null)
{
    /// <summary>The admin result body the result is recorded with.</summary>
    public MatchResultBody ToResultBody() =>
        new(Status, Sets, WinnerSide, CourtId, CourtName, ScheduledAt, StartedAt, FinishedAt, Goals, Penalties);
}

/// <summary>Where a result came from; stored with the result for audit.</summary>
/// <param name="Channel"><c>whatsapp</c>, <c>api</c>, <c>audio</c> or <c>other</c> (exact, lowercase).</param>
/// <param name="Reference">Optional external reference, e.g. the message id (at most 200 characters).</param>
/// <param name="ReportedBy">Optional reporter, e.g. a name or phone (at most 200 characters).</param>
public sealed record IntegrationResultSourceBody(string? Channel, string? Reference = null, string? ReportedBy = null);

/// <summary>The recorded match and the next match its winner feeds (null when there is none, e.g. the final).</summary>
public sealed record IntegrationMatchResultResponse(IntegrationMatchResponse Match, IntegrationMatchResponse? NextMatch);

/// <summary>A recorded result; <see cref="Replayed"/> when it is the stored response of an earlier identical request.</summary>
public sealed record IntegrationRecordedResult(IntegrationMatchResultResponse Response, bool Replayed);
