namespace ZonarHub.Application.Features.AdminTournaments;

/// <summary>An admin tournament. Timestamps are UTC.</summary>
/// <param name="RegistrationsClosed">
/// True while the organizer keeps the registrations closed (<c>POST …/registrations/close</c>), whatever the registration
/// dates; read-only here, changed by the close and reopen endpoints.
/// </param>
/// <param name="RegistrationsClosedAtUtc">When the registrations were closed; null while they are not.</param>
/// <param name="CategoryTolerance">
/// Levels a player's category may differ from the tournament's (or a profile slot's) category: 0 (default) to 3.
/// </param>
/// <param name="TeamMinMembers">Teams tournaments only: fewest members of a registered team (1 to 50); null does not restrict.</param>
/// <param name="TeamMaxMembers">Teams tournaments only: most members of a registered team (1 to 50); null does not restrict.</param>
/// <param name="MatchDurationMinutes">Fixed duration of every match of the schedule, in minutes (15 to 300, default 90).</param>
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
    DateTime? RegistrationsClosedAtUtc,
    int CategoryTolerance,
    int? TeamMinMembers = null,
    int? TeamMaxMembers = null,
    int MatchDurationMinutes = 90);

public sealed record TournamentListResponse(IReadOnlyList<TournamentResponse> Items);
