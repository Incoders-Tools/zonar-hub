namespace ZonarHub.Application.Features.AdminTournaments;

/// <summary>An admin tournament. Timestamps are UTC.</summary>
/// <param name="RegistrationsClosed">
/// True while the organizer keeps the registrations closed (<c>POST …/registrations/close</c>), whatever the registration
/// dates; read-only here, changed by the close and reopen endpoints.
/// </param>
/// <param name="RegistrationsClosedAtUtc">When the registrations were closed; null while they are not.</param>
public sealed record TournamentResponse(
    Guid Id,
    Guid OrganizationId,
    string Name,
    string? Key,
    Guid? ComplexId,
    Guid SportId,
    Guid? CategoryId,
    Guid? GenderId,
    Guid? ModalityId,
    Guid? TournamentTypeId,
    Guid? RuleSetId,
    string? Status,
    DateOnly StartDate,
    DateOnly EndDate,
    DateOnly? RegistrationStartDate,
    DateOnly? RegistrationEndDate,
    int? MaxPairs,
    string? Description,
    string? Rules,
    string? ImageUrl,
    string? CoverImageUrl,
    decimal? RegistrationFeePerPair,
    decimal? PrizeMoney,
    int? PointsToAward,
    decimal? SumValue,
    string? Observations,
    bool IsActive,
    IReadOnlyList<Guid> SelectedCourtIds,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc,
    bool IsPublic,
    string? PublicSlug,
    bool RegistrationsClosed,
    DateTime? RegistrationsClosedAtUtc);

public sealed record TournamentListResponse(IReadOnlyList<TournamentResponse> Items);
