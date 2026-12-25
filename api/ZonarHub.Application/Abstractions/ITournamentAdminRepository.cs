namespace ZonarHub.Application.Abstractions;

/// <summary>
/// Flat read/write repository for the admin tournaments endpoint.
/// Mirrors every column the admin frontend expects to round-trip;
/// the canonical Tournament domain entity / ITournamentRepository remain
/// dedicated to the simpler use cases (dashboard counters, onboarding).
/// </summary>
public interface ITournamentAdminRepository
{
    Task<IReadOnlyList<TournamentAdminDto>> ListByOrganizationAsync(
        Guid organizationId,
        CancellationToken cancellationToken = default);

    Task<TournamentAdminDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    /// <exception cref="TournamentPublicSlugConflictException">The public slug is already used by another tournament.</exception>
    Task<TournamentAdminDto> AddAsync(TournamentAdminDto tournament, CancellationToken cancellationToken = default);

    /// <summary>
    /// Overwrites the tournament's columns except the registration closing (<see cref="TournamentAdminDto.RegistrationsClosed"/>
    /// and <see cref="TournamentAdminDto.RegistrationsClosedAtUtc"/>), which only <see cref="SetRegistrationsClosedAsync"/> writes.
    /// </summary>
    /// <exception cref="TournamentPublicSlugConflictException">The public slug is already used by another tournament.</exception>
    Task<TournamentAdminDto> UpdateAsync(TournamentAdminDto tournament, CancellationToken cancellationToken = default);

    /// <summary>
    /// Closes (<paramref name="closed"/> true, at <paramref name="nowUtc"/>) or reopens the tournament's registrations and
    /// touches its update time. A tournament already in that state is left as it is, so a repeated close keeps the first
    /// close time. An unknown id writes nothing.
    /// </summary>
    Task SetRegistrationsClosedAsync(Guid id, bool closed, DateTime nowUtc, CancellationToken cancellationToken = default);

    Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);
}

/// <param name="CategoryTolerance">
/// Levels a player's category may differ from the required one in the D3 eligibility check (0 to
/// <see cref="ZonarHub.Domain.Registrations.RegistrationEligibility.MaxCategoryTolerance"/>).
/// </param>
/// <param name="TeamMinMembers">Fewest members of a registered team (teams modality only; null does not restrict).</param>
/// <param name="TeamMaxMembers">Most members of a registered team (teams modality only; null does not restrict).</param>
/// <param name="MatchDurationMinutes">
/// Fixed duration of every match, in minutes (<see cref="ZonarHub.Domain.Scheduling.MatchDuration"/>: 15 to 300, default 90).
/// </param>
public sealed record TournamentAdminDto(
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
    bool IsPublic = false,
    string? PublicSlug = null,
    bool RegistrationsClosed = false,
    DateTime? RegistrationsClosedAtUtc = null,
    int CategoryTolerance = 0,
    int? TeamMinMembers = null,
    int? TeamMaxMembers = null,
    int MatchDurationMinutes = ZonarHub.Domain.Scheduling.MatchDuration.DefaultMinutes);

/// <summary>
/// Raised by <see cref="ITournamentAdminRepository"/> when a save hits the unique public slug index, so the
/// caller can retry with a freshly generated slug.
/// </summary>
public sealed class TournamentPublicSlugConflictException(string publicSlug)
    : Exception($"The tournament public slug '{publicSlug}' is already in use.")
{
    public string PublicSlug { get; } = publicSlug;
}
