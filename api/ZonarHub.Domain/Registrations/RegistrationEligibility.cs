using ZonarHub.Domain.Common;
using ZonarHub.Domain.Teams;

namespace ZonarHub.Domain.Registrations;

/// <summary>The player data of one filled slot that the D3 rules read.</summary>
public sealed record EligibilityCandidate(int SlotNumber, Guid? GenderId, Guid? CategoryId, DateOnly? BirthDate);

/// <summary>
/// Catalog facts the D3 rules need: the level of every category, the genders that do not restrict a slot (the
/// <c>mixed</c> gender of a mixed tournament admits any player) and the player genders that a gendered slot admits only
/// after an organizer's review (the <c>unspecified</c> gender).
/// </summary>
public sealed record EligibilityCatalog(
    IReadOnlyDictionary<Guid, int> CategoryLevels,
    IReadOnlySet<Guid> UnrestrictedGenderIds,
    IReadOnlySet<Guid> ReviewGenderIds);

/// <summary>
/// D3 server-side eligibility of a registration's participants against participant slots: those of the tournament's
/// eligibility profile, else <see cref="TournamentSlots"/> from the tournament's own modality, gender and category. The
/// frontend <c>EligibilityValidationService</c> mirrors these rules.
/// </summary>
/// <remarks>
/// Every filled slot must exist in the rules and every required slot must be filled. Per slot, in slot order: a gender
/// rule needs the same gender, or a review gender (<see cref="RequiresGenderReview"/>); a category rule needs a player category at most the
/// tournament's category tolerance levels away (also for a profile slot);
/// an age rule needs a birth date whose whole years on <c>today</c> fall in the range. Missing player data never proves
/// eligibility, so it fails the rule it is needed for.
/// </remarks>
public static class RegistrationEligibility
{
    /// <summary>Category tolerance of a tournament that does not set one: the player's category must be the required one.</summary>
    public const int DefaultCategoryTolerance = 0;

    /// <summary>Highest category tolerance a tournament may set.</summary>
    public const int MaxCategoryTolerance = 3;

    /// <summary>True for a tournament category tolerance from <see cref="DefaultCategoryTolerance"/> to <see cref="MaxCategoryTolerance"/>.</summary>
    public static bool IsValidCategoryTolerance(int tolerance) => tolerance is >= 0 and <= MaxCategoryTolerance;

    /// <summary>
    /// Slots of a tournament without profile: <c>single</c> one required slot, <c>teams</c> up to
    /// <see cref="Team.MaxMembers"/> optional slots (one per team member), any other modality (doubles, none or unknown) two
    /// required slots; each with the tournament's gender and category and no age limits.
    /// </summary>
    public static IReadOnlyList<EligibilitySlot> TournamentSlots(string? modalityKey, Guid? genderId, Guid? categoryId)
    {
        var (count, required) = modalityKey switch
        {
            "single" => (1, true),
            Team.ModalityKey => (Team.MaxMembers, false),
            _ => (2, true),
        };
        return Enumerable.Range(1, count)
            .Select(slot => new EligibilitySlot(slot, genderId, categoryId, null, null, null, required))
            .ToList();
    }

    /// <summary>
    /// Success when the candidates satisfy the slots; otherwise the first failure: <see cref="RegistrationErrors.InvalidSlot"/>,
    /// <see cref="RegistrationErrors.RequiredSlotMissing"/>, then per slot <see cref="RegistrationErrors.GenderMismatch"/>,
    /// <see cref="RegistrationErrors.CategoryOutOfRange"/> or <see cref="RegistrationErrors.AgeOutOfRange"/>.
    /// </summary>
    /// <param name="categoryTolerance">The tournament's tolerance: levels a player's category may differ from a slot's.</param>
    public static Result Check(
        IReadOnlyList<EligibilitySlot> slots,
        IReadOnlyList<EligibilityCandidate> candidates,
        EligibilityCatalog catalog,
        DateOnly today,
        int categoryTolerance)
    {
        var rules = slots.ToDictionary(slot => slot.SlotNumber);
        if (candidates.Any(candidate => !rules.ContainsKey(candidate.SlotNumber)))
            return Result.Failure(RegistrationErrors.InvalidSlot);

        var filled = candidates.Select(candidate => candidate.SlotNumber).ToHashSet();
        if (slots.Any(slot => slot.Required && !filled.Contains(slot.SlotNumber)))
            return Result.Failure(RegistrationErrors.RequiredSlotMissing);

        foreach (var candidate in candidates.OrderBy(candidate => candidate.SlotNumber))
        {
            var slot = rules[candidate.SlotNumber];
            if (IsGendered(slot, catalog) && candidate.GenderId != slot.GenderId && !IsReviewGender(candidate, catalog))
                return Result.Failure(RegistrationErrors.GenderMismatch);

            if (slot.CategoryId is { } category && !IsWithinTolerance(candidate.CategoryId, category, catalog, categoryTolerance))
                return Result.Failure(RegistrationErrors.CategoryOutOfRange);

            if ((slot.MinAge is not null || slot.MaxAge is not null) && !IsAgeInRange(candidate.BirthDate, slot, today))
                return Result.Failure(RegistrationErrors.AgeOutOfRange);
        }

        return Result.Success();
    }

    /// <summary>
    /// True when a candidate with a review gender (<c>unspecified</c>) fills a slot whose gender restricts it (not none and
    /// not <c>mixed</c>): <see cref="Check"/> admits it, but the registration waits pending for the organizer, who checks
    /// the gender before confirming. A candidate without any gender is not a review case; <see cref="Check"/> refuses it.
    /// </summary>
    public static bool RequiresGenderReview(
        IReadOnlyList<EligibilitySlot> slots,
        IReadOnlyList<EligibilityCandidate> candidates,
        EligibilityCatalog catalog)
    {
        var rules = slots.ToDictionary(slot => slot.SlotNumber);
        return candidates.Any(candidate =>
            rules.TryGetValue(candidate.SlotNumber, out var slot)
            && IsGendered(slot, catalog)
            && IsReviewGender(candidate, catalog));
    }

    /// <summary>Whole years from <paramref name="birthDate"/> to <paramref name="day"/>.</summary>
    public static int AgeOn(DateOnly birthDate, DateOnly day)
    {
        var age = day.Year - birthDate.Year;
        return birthDate.AddYears(age) > day ? age - 1 : age;
    }

    private static bool IsGendered(EligibilitySlot slot, EligibilityCatalog catalog) =>
        slot.GenderId is { } gender && !catalog.UnrestrictedGenderIds.Contains(gender);

    private static bool IsReviewGender(EligibilityCandidate candidate, EligibilityCatalog catalog) =>
        candidate.GenderId is { } gender && catalog.ReviewGenderIds.Contains(gender);

    private static bool IsWithinTolerance(Guid? playerCategory, Guid requiredCategory, EligibilityCatalog catalog, int tolerance) =>
        playerCategory is { } category
        && catalog.CategoryLevels.TryGetValue(category, out var playerLevel)
        && catalog.CategoryLevels.TryGetValue(requiredCategory, out var requiredLevel)
        && Math.Abs(playerLevel - requiredLevel) <= tolerance;

    private static bool IsAgeInRange(DateOnly? birthDate, EligibilitySlot slot, DateOnly today)
    {
        if (birthDate is not { } born)
            return false;

        var age = AgeOn(born, today);
        return (slot.MinAge is null || age >= slot.MinAge) && (slot.MaxAge is null || age <= slot.MaxAge);
    }
}
