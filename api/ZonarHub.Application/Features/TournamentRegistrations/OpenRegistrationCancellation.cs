using ZonarHub.Application.Abstractions;
using ZonarHub.Domain.Common;
using ZonarHub.Domain.Registrations;

namespace ZonarHub.Application.Features.TournamentRegistrations;

/// <summary>
/// Cancels the registrations still waiting for the organizer when what they register is refused: a rejected player
/// (registration-experience) or a rejected team (teams). Shared by both rejections.
/// </summary>
internal static class OpenRegistrationCancellation
{
    /// <summary>The registrations a rejection cancels: those still waiting for the organizer.</summary>
    public static readonly RegistrationStatus[] OpenStatuses = [RegistrationStatus.Pending, RegistrationStatus.Waitlisted];

    /// <summary>
    /// Cancels each registration in order and stops at the first refusal. A registration changed meanwhile is read again
    /// once and cancelled while still open.
    /// </summary>
    public static async Task<Result> CancelAllAsync(
        ITournamentRegistrationRepository registrations,
        IEnumerable<TournamentRegistrationDetails> open,
        CancellationToken cancellationToken)
    {
        foreach (var registration in open)
        {
            var cancelled = await CancelAsync(registrations, registration, cancellationToken);
            if (cancelled.IsFailure)
                return cancelled;
        }

        return Result.Success();
    }

    private static async Task<Result> CancelAsync(
        ITournamentRegistrationRepository registrations,
        TournamentRegistrationDetails registration,
        CancellationToken cancellationToken)
    {
        var written = await CancelAtAsync(registrations, registration.Version, cancellationToken);
        if (written.IsSuccess || written.Error != RegistrationErrors.ConcurrentModification)
            return written;

        var current = await registrations.GetAsync(registration.Registration.TournamentId.Value, registration.Registration.Id, cancellationToken);
        return current is not null && OpenStatuses.Contains(current.Registration.Status)
            ? await CancelAtAsync(registrations, current.Version, cancellationToken)
            : Result.Success();
    }

    private static Task<Result> CancelAtAsync(
        ITournamentRegistrationRepository registrations,
        TournamentRegistrationVersion version,
        CancellationToken cancellationToken) =>
        PersistenceWrites.TryAsync(() => (Task)registrations.TransitionAsync(version, RegistrationStatus.Cancelled, cancellationToken));
}
