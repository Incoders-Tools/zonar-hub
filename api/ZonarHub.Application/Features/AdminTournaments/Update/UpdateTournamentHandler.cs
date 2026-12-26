using MediatR;
using ZonarHub.Application.Abstractions;
using ZonarHub.Domain.Common;
using ZonarHub.Domain.Organizations;
using ZonarHub.Domain.Registrations;
using ZonarHub.Domain.Scheduling;
using ZonarHub.Domain.Users;

namespace ZonarHub.Application.Features.AdminTournaments.Update;

public sealed class UpdateTournamentHandler
    : IRequestHandler<UpdateTournamentCommand, Result<TournamentResponse>>
{
    private readonly TournamentOrganizationAccess _access;
    private readonly TournamentPlanGuard _planGuard;
    private readonly ITournamentAdminRepository _tournaments;
    private readonly IGenderRepository _genders;
    private readonly ITournamentModalityRepository _modalities;
    private readonly IClock _clock;

    public UpdateTournamentHandler(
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
        UpdateTournamentCommand request,
        CancellationToken cancellationToken)
    {
        var current = await _tournaments.GetByIdAsync(request.Id, cancellationToken);
        if (current is null)
        {
            return Result.Failure<TournamentResponse>(AdminTournamentErrors.NotFound);
        }

        if (!await _access.CanAccessAsync(current.OrganizationId, cancellationToken))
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

        var tolerance = request.CategoryTolerance ?? current.CategoryTolerance;
        if (!RegistrationEligibility.IsValidCategoryTolerance(tolerance))
        {
            return Result.Failure<TournamentResponse>(AdminTournamentErrors.InvalidCategoryTolerance);
        }

        var matchDuration = request.MatchDurationMinutes ?? current.MatchDurationMinutes;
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

        if (TournamentPlanGuard.AppliesToUpdate(current, request.StartDate, request.EndDate, request.Status))
        {
            var plan = await _planGuard.CheckAsync(
                current.OrganizationId, current.Id, request.StartDate, request.EndDate, cancellationToken);
            if (plan.IsFailure)
            {
                return Result.Failure<TournamentResponse>(plan.Error);
            }
        }

        var dto = current with
        {
            Name = name,
            Key = string.IsNullOrWhiteSpace(request.Key) ? null : request.Key.Trim(),
            ComplexId = request.ComplexId,
            SportId = request.SportId,
            CategoryId = request.CategoryId,
            GenderId = request.GenderId,
            ModalityId = request.ModalityId,
            TournamentTypeId = request.TournamentTypeId,
            RuleSetId = request.RuleSetId,
            Status = string.IsNullOrWhiteSpace(request.Status) ? null : request.Status,
            StartDate = request.StartDate,
            EndDate = request.EndDate,
            RegistrationStartDate = request.RegistrationStartDate,
            RegistrationEndDate = request.RegistrationEndDate,
            MaxPairs = request.MaxPairs,
            Description = request.Description,
            Rules = request.Rules,
            ImageUrl = request.ImageUrl,
            CoverImageUrl = request.CoverImageUrl,
            RegistrationFeePerPair = request.RegistrationFeePerPair,
            PrizeMoney = request.PrizeMoney,
            PointsToAward = request.PointsToAward,
            SumValue = request.SumValue,
            Observations = request.Observations,
            IsActive = request.IsActive,
            SelectedCourtIds = request.SelectedCourtIds ?? [],
            IsPublic = request.IsPublic,
            CategoryTolerance = tolerance,
            TeamMinMembers = teamSize.Value.Min,
            TeamMaxMembers = teamSize.Value.Max,
            MatchDurationMinutes = matchDuration,
            UpdatedAtUtc = _clock.UtcNow
        };

        var updated = await TournamentPublicSlugGeneration.SaveAsync(
            dto,
            candidate => _tournaments.UpdateAsync(candidate, cancellationToken));
        return Result.Success(TournamentMapper.ToResponse(updated));
    }
}
