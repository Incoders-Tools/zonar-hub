using ZonarHub.Domain.Common;

namespace ZonarHub.Domain.Registrations;

/// <summary>A requested seed rank of one registration; null clears its seed.</summary>
public readonly record struct RegistrationSeed(TournamentRegistrationId RegistrationId, int? SeedRank);

/// <summary>What the seed rules read of a stored registration of the tournament.</summary>
public readonly record struct RegistrationSeedState(TournamentRegistrationId RegistrationId, RegistrationStatus Status, int? SeedRank);

/// <summary>
/// Seed ranks of a tournament's confirmed registrations for the draw. A request lists some registrations with their new
/// rank (null clears it); the registrations it does not list keep their seed. Only a confirmed registration has a seed,
/// so a registration that leaves the confirmed status loses it.
/// </summary>
public static class RegistrationSeeding
{
    /// <summary>
    /// The seed ranks that change when <paramref name="requested"/> is applied to the tournament's
    /// <paramref name="registrations"/>, by registration (entries that keep their current rank are left out).
    /// </summary>
    /// <remarks>
    /// Each entry, in order: <see cref="RegistrationErrors.NotFoundInTournament"/> for a registration that is not in
    /// <paramref name="registrations"/>, <see cref="RegistrationErrors.SeedNotConfirmed"/> for one that is not confirmed
    /// (also to clear), <see cref="RegistrationErrors.SeedOutOfRange"/> for a rank below 1 or above the number of confirmed
    /// registrations, <see cref="RegistrationErrors.SeedDuplicate"/> for a registration listed twice. Then
    /// <see cref="RegistrationErrors.SeedDuplicate"/> when two registrations would share a rank once the request is applied
    /// (the unlisted ones keep theirs, so a swap lists both). The range is checked on the requested ranks only: an unlisted
    /// rank stays as it is.
    /// </remarks>
    public static Result<IReadOnlyDictionary<TournamentRegistrationId, int?>> Apply(
        IReadOnlyCollection<RegistrationSeedState> registrations,
        IReadOnlyCollection<RegistrationSeed> requested)
    {
        ArgumentNullException.ThrowIfNull(registrations);
        ArgumentNullException.ThrowIfNull(requested);

        var current = registrations.ToDictionary(r => r.RegistrationId);
        var confirmed = registrations.Count(r => r.Status == RegistrationStatus.Confirmed);
        var listed = new Dictionary<TournamentRegistrationId, int?>();
        foreach (var seed in requested)
        {
            if (!current.TryGetValue(seed.RegistrationId, out var registration))
                return Failure(RegistrationErrors.NotFoundInTournament);
            if (registration.Status != RegistrationStatus.Confirmed)
                return Failure(RegistrationErrors.SeedNotConfirmed);
            if (seed.SeedRank is { } rank && (rank < 1 || rank > confirmed))
                return Failure(RegistrationErrors.SeedOutOfRange);
            if (!listed.TryAdd(seed.RegistrationId, seed.SeedRank))
                return Failure(RegistrationErrors.SeedDuplicate);
        }

        var ranks = registrations
            .Select(r => listed.TryGetValue(r.RegistrationId, out var rank) ? rank : r.SeedRank)
            .OfType<int>()
            .ToList();
        if (ranks.Count != ranks.Distinct().Count())
            return Failure(RegistrationErrors.SeedDuplicate);

        return Result.Success<IReadOnlyDictionary<TournamentRegistrationId, int?>>(listed
            .Where(entry => current[entry.Key].SeedRank != entry.Value)
            .ToDictionary(entry => entry.Key, entry => entry.Value));
    }

    private static Result<IReadOnlyDictionary<TournamentRegistrationId, int?>> Failure(Error error) =>
        Result.Failure<IReadOnlyDictionary<TournamentRegistrationId, int?>>(error);
}
