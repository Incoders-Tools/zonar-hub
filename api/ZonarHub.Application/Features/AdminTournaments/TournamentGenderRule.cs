using ZonarHub.Application.Abstractions;
using ZonarHub.Domain.Common;

namespace ZonarHub.Application.Features.AdminTournaments;

/// <summary>
/// A tournament may only require a gender that applies to tournaments (the seeded <c>unspecified</c> does not). An id
/// missing from the catalog is left to the store's foreign key, as before.
/// </summary>
internal static class TournamentGenderRule
{
    public static async Task<Result> CheckAsync(IGenderRepository genders, Guid? genderId, CancellationToken cancellationToken)
    {
        if (genderId is not { } id)
            return Result.Success();

        var gender = await genders.GetByIdAsync(id, cancellationToken);
        return gender is { AppliesToTournaments: false }
            ? Result.Failure(AdminTournamentErrors.GenderNotAllowed)
            : Result.Success();
    }
}
