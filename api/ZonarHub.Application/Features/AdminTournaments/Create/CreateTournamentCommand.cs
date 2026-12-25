using MediatR;
using ZonarHub.Domain.Common;

namespace ZonarHub.Application.Features.AdminTournaments.Create;

/// <param name="CategoryTolerance">0 to 3; null stores the default 0.</param>
/// <param name="TeamMinMembers">Teams modality only: 1 to 50, at most <paramref name="TeamMaxMembers"/>; null does not restrict. Stored as null for other modalities.</param>
/// <param name="TeamMaxMembers">Teams modality only: 1 to 50; null does not restrict. Stored as null for other modalities.</param>
/// <param name="MatchDurationMinutes">15 to 300 minutes; null stores the default 90.</param>
public sealed record CreateTournamentCommand(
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
    bool IsPublic = false,
    int? CategoryTolerance = null,
    int? TeamMinMembers = null,
    int? TeamMaxMembers = null,
    int? MatchDurationMinutes = null)
    : IRequest<Result<TournamentResponse>>;
