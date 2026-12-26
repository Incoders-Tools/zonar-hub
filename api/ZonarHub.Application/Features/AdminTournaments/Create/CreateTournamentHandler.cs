using MediatR;
using ZonarHub.Application.Abstractions;
using ZonarHub.Domain.Common;
using ZonarHub.Domain.Organizations;
using ZonarHub.Domain.Registrations;
using ZonarHub.Domain.Scheduling;
using ZonarHub.Domain.Users;

namespace ZonarHub.Application.Features.AdminTournaments.Create;

public sealed class CreateTournamentHandler
    : IRequestHandler<CreateTournamentCommand, Result<TournamentResponse>>
{
    private readonly TournamentOrganizationAccess _access;
    private readonly TournamentPlanGuard _planGuard;
    private readonly ITournamentAdminRepository _tournaments;
    private readonly IGenderRepository _genders;
    private readonly ITournamentModalityRepository _modalities;
    private readonly IClock _clock;

    public CreateTournamentHandler(
        ICurrentUser currentUser,
        IUserRepository users,
        IOrganizationRepository organizations,
        ITournamentAdminRepository tournaments,
        IGenderRepository genders,
        ITournamentModalityRepository modalities,
        IClock clock)
    {
        _access = new TournamentOrganizationAccess(currentUser, users, organizations);
        _planGuard = new TournamentPlanGuard(_access, organizations, tournaments);
        _tournaments = tournaments;
        _genders = genders;
        _modalities = modalities;
        _clock = clock;
    }

    public async Task<Result<TournamentResponse>> Handle(
        CreateTournamentCommand request,
        CancellationToken cancellationToken)
    {
        if (request.OrganizationId == Guid.Empty)
        {
            return Result.Failure<TournamentResponse>(AdminTournamentErrors.OrganizationRequired);
        }

        if (!await _access.CanAccessAsync(request.OrganizationId, cancellationToken))
        {
            return Result.Failure<TournamentResponse>(AdminTournamentErrors.Forbidden);
        }

        var name = (request.Name ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            return Result.Failure<TournamentResponse>(AdminTournamentErrors.NameRequired);
        }

        if (request.SportId == Guid.Empty)
        {
            return Result.Failure<TournamentResponse>(AdminTournamentErrors.SportRequired);
        }

        if (request.EndDate < request.StartDate)
        {
            return Result.Failure<TournamentResponse>(AdminTournamentErrors.InvalidDateRange);
        }

        var tolerance = request.CategoryTolerance ?? RegistrationEligibility.DefaultCategoryTolerance;
        if (!RegistrationEligibility.IsValidCategoryTolerance(tolerance))
        {
            return Result.Failure<TournamentResponse>(AdminTournamentErrors.InvalidCategoryTolerance);
        }

        var matchDuration = request.MatchDurationMinutes ?? MatchDuration.DefaultMinutes;
        if (!MatchDuration.IsValid(matchDuration))
        {
            return Result.Failure<TournamentResponse>(AdminTournamentErrors.InvalidMatchDuration);
        }

        var gender = await TournamentGenderRule.CheckAsync(_genders, request.GenderId, cancellationToken);
        if (gender.IsFailure)
        {
            return Result.Failure<TournamentResponse>(gender.Error);
        }

        var teamSize = await TeamsModality.TeamSizeAsync(
            _modalities, request.ModalityId, request.TeamMinMembers, request.TeamMaxMembers, cancellationToken);
        if (teamSize.IsFailure)
        {
            return Result.Failure<TournamentResponse>(teamSize.Error);
        }

        if (!TournamentPlanGuard.IsCancelled(request.Status))
        {
            var plan = await _planGuard.CheckAsync(
                request.OrganizationId, null, request.StartDate, request.EndDate, cancellationToken);
            if (plan.IsFailure)
            {
                return Result.Failure<TournamentResponse>(plan.Error);
            }
        }

        var nowUtc = _clock.UtcNow;
        var dto = new TournamentAdminDto(
            Guid.NewGuid(),
            request.OrganizationId,
            name,
            string.IsNullOrWhiteSpace(request.Key) ? null : request.Key.Trim(),
            request.ComplexId,
            request.SportId,
            request.CategoryId,
            request.GenderId,
            request.ModalityId,
            request.TournamentTypeId,
            request.RuleSetId,
            string.IsNullOrWhiteSpace(request.Status) ? null : request.Status,
            request.StartDate,
            request.EndDate,
            request.RegistrationStartDate,
            request.RegistrationEndDate,
            request.MaxPairs,
            request.Description,
            request.Rules,
            request.ImageUrl,
            request.CoverImageUrl,
            request.RegistrationFeePerPair,
            request.PrizeMoney,
            request.PointsToAward,
            request.SumValue,
            request.Observations,
            request.IsActive,
            request.SelectedCourtIds ?? [],
            nowUtc,
            nowUtc,
            request.IsPublic,
            CategoryTolerance: tolerance,
            TeamMinMembers: teamSize.Value.Min,
            TeamMaxMembers: teamSize.Value.Max,
            MatchDurationMinutes: matchDuration);

        var inserted = await TournamentPublicSlugGeneration.SaveAsync(
            dto,
            candidate => _tournaments.AddAsync(candidate, cancellationToken));
        return Result.Success(TournamentMapper.ToResponse(inserted));
    }
}
