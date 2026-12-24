using ZonarHub.Application.Abstractions;
using ZonarHub.Domain.Common;
using ZonarHub.Domain.Teams;

namespace ZonarHub.Application.Features.AdminTournaments;

/// <summary>
/// Whether a tournament registers teams (S1 of teams): its modality is the <see cref="Team.ModalityKey"/> modality. Shared by
/// the tournament team size, the backoffice and the public registrations.
/// </summary>
internal static class TeamsModality
{
    /// <summary>True when <paramref name="modalityId"/> is the teams modality; false without a modality or for an unknown one.</summary>
    public static async Task<bool> IsTeamsAsync(ITournamentModalityRepository modalities, Guid? modalityId, CancellationToken cancellationToken) =>
        modalityId is { } id && (await modalities.GetByIdAsync(id, cancellationToken))?.Key == Team.ModalityKey;

    /// <summary>
    /// The team size a tournament stores (S4 of teams): the requested bounds for a teams tournament, checked with
    /// <see cref="TeamSize.IsValid"/> (<see cref="AdminTournamentErrors.InvalidTeamSize"/>); none for any other modality.
    /// </summary>
    public static async Task<Result<(int? Min, int? Max)>> TeamSizeAsync(
        ITournamentModalityRepository modalities,
        Guid? modalityId,
        int? min,
        int? max,
        CancellationToken cancellationToken)
    {
        if (!await IsTeamsAsync(modalities, modalityId, cancellationToken))
            return Result.Success<(int?, int?)>((null, null));

        return TeamSize.IsValid(min, max)
            ? Result.Success<(int?, int?)>((min, max))
            : Result.Failure<(int?, int?)>(AdminTournamentErrors.InvalidTeamSize);
    }
}
