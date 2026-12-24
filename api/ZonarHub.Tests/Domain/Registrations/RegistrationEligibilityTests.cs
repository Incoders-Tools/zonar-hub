using ZonarHub.Domain.Registrations;

namespace ZonarHub.Tests.Domain.Registrations;

/// <summary>
/// D3 server-side eligibility: participants per modality, required and unknown slots, gender, category within the
/// tournament's tolerance and age in whole years, checked slot by slot.
/// </summary>
public class RegistrationEligibilityTests
{
    private const int OneLevel = 1;
    private static readonly DateOnly Today = new(2026, 11, 11);
    private static readonly Guid Male = Guid.NewGuid();
    private static readonly Guid Female = Guid.NewGuid();
    private static readonly Guid Mixed = Guid.NewGuid();
    private static readonly Guid Unspecified = Guid.NewGuid();
    private static readonly Guid Third = Guid.NewGuid();
    private static readonly Guid Fourth = Guid.NewGuid();
    private static readonly Guid Fifth = Guid.NewGuid();

    private static readonly EligibilityCatalog Catalog = new(
        new Dictionary<Guid, int> { [Third] = 3, [Fourth] = 4, [Fifth] = 5 },
        new HashSet<Guid> { Mixed },
        new HashSet<Guid> { Unspecified });

    [Theory]
    [InlineData("single", 1, true)]
    [InlineData("doubles", 2, true)]
    [InlineData(null, 2, true)]
    [InlineData("unknown", 2, true)]
    [InlineData("teams", RegistrationParticipant.MaxSlotNumber, false)]
    public void TournamentSlots_FollowTheModality(string? modalityKey, int count, bool required)
    {
        var slots = RegistrationEligibility.TournamentSlots(modalityKey, Male, Fourth);

        Assert.Equal(Enumerable.Range(1, count), slots.Select(s => s.SlotNumber));
        Assert.All(slots, slot =>
        {
            Assert.Equal(Male, slot.GenderId);
            Assert.Equal(Fourth, slot.CategoryId);
            Assert.Null(slot.MinAge);
            Assert.Null(slot.MaxAge);
            Assert.Equal(required, slot.Required);
        });
    }

    [Fact]
    public void Check_EligiblePair_Succeeds()
    {
        var slots = RegistrationEligibility.TournamentSlots("doubles", Male, Fourth);

        var result = RegistrationEligibility.Check(
            slots, [Candidate(1, Male, Third), Candidate(2, Male, Fifth)], Catalog, Today, OneLevel);

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public void Check_MissingRequiredSlot_IsRefused()
    {
        var slots = RegistrationEligibility.TournamentSlots("doubles", null, null);

        var result = RegistrationEligibility.Check(slots, [Candidate(1)], Catalog, Today, OneLevel);

        Assert.Equal(RegistrationErrors.RequiredSlotMissing, result.Error);
    }

    [Fact]
    public void Check_OptionalSlotsMayStayEmpty()
    {
        var slots = RegistrationEligibility.TournamentSlots("teams", null, null);

        Assert.True(RegistrationEligibility.Check(slots, [Candidate(1), Candidate(4)], Catalog, Today, OneLevel).IsSuccess);
    }

    [Fact]
    public void Check_SlotOutsideTheRules_IsRefused()
    {
        var slots = RegistrationEligibility.TournamentSlots("single", null, null);

        var result = RegistrationEligibility.Check(slots, [Candidate(1), Candidate(2)], Catalog, Today, OneLevel);

        Assert.Equal(RegistrationErrors.InvalidSlot, result.Error);
    }

    [Theory]
    [InlineData("female")]
    [InlineData("none")]
    public void Check_GenderOtherThanTheSlots_IsRefused(string playerGender)
    {
        var slots = RegistrationEligibility.TournamentSlots("single", Male, null);
        var gender = playerGender == "female" ? Female : (Guid?)null;

        var result = RegistrationEligibility.Check(slots, [Candidate(1, gender)], Catalog, Today, OneLevel);

        Assert.Equal(RegistrationErrors.GenderMismatch, result.Error);
    }

    [Fact]
    public void Check_MixedGender_DoesNotRestrictEachPlayer()
    {
        var slots = RegistrationEligibility.TournamentSlots("doubles", Mixed, null);

        var result = RegistrationEligibility.Check(slots, [Candidate(1, Male), Candidate(2, Female)], Catalog, Today, OneLevel);

        Assert.True(result.IsSuccess);
    }

    [Theory]
    [InlineData("third", true)]
    [InlineData("fourth", true)]
    [InlineData("fifth", true)]
    [InlineData("none", false)]
    [InlineData("unknown", false)]
    public void Check_Category_WithAToleranceOfOne_AllowsOneLevel(string playerCategory, bool eligible)
    {
        var slots = RegistrationEligibility.TournamentSlots("single", null, Fourth);
        Guid? category = playerCategory switch
        {
            "third" => Third,
            "fourth" => Fourth,
            "fifth" => Fifth,
            "unknown" => Guid.NewGuid(),
            _ => null,
        };

        var result = RegistrationEligibility.Check(slots, [Candidate(1, category: category)], Catalog, Today, OneLevel);

        Assert.Equal(eligible, result.IsSuccess);
        if (!eligible)
            Assert.Equal(RegistrationErrors.CategoryOutOfRange, result.Error);
    }

    [Fact]
    public void Check_CategoryTwoLevelsAway_IsRefused()
    {
        var second = Guid.NewGuid();
        var catalog = Catalog with { CategoryLevels = new Dictionary<Guid, int> { [second] = 2, [Fourth] = 4 } };
        var slots = RegistrationEligibility.TournamentSlots("single", null, Fourth);

        var result = RegistrationEligibility.Check(slots, [Candidate(1, category: second)], catalog, Today, OneLevel);

        Assert.Equal(RegistrationErrors.CategoryOutOfRange, result.Error);
    }

    [Theory]
    [InlineData(0, 0, true)]
    [InlineData(0, 1, false)]
    [InlineData(0, -1, false)]
    [InlineData(1, 1, true)]
    [InlineData(1, -1, true)]
    [InlineData(1, 2, false)]
    [InlineData(3, 3, true)]
    [InlineData(3, -3, true)]
    [InlineData(3, 4, false)]
    public void Check_Category_AllowsExactlyTheTournamentsTolerance(int tolerance, int levelsAway, bool eligible)
    {
        // The tournament asks for the 4th category; the player is levelsAway levels from it (catalog levels 0..8).
        var levels = Enumerable.Range(0, 9).ToDictionary(level => Guid.NewGuid(), level => level);
        var required = levels.Single(l => l.Value == 4).Key;
        var player = levels.Single(l => l.Value == 4 + levelsAway).Key;
        var catalog = Catalog with { CategoryLevels = levels };
        var slots = RegistrationEligibility.TournamentSlots("doubles", null, required);

        var result = RegistrationEligibility.Check(slots, [Candidate(1, category: player), Candidate(2, category: required)], catalog, Today, tolerance);

        Assert.Equal(eligible, result.IsSuccess);
        if (!eligible)
            Assert.Equal(RegistrationErrors.CategoryOutOfRange, result.Error);
    }

    [Fact]
    public void Check_ProfileSlotCategory_UsesTheGivenTolerance()
    {
        EligibilitySlot[] slots = [new(1, null, Fourth, null, null, "Drive", true)];

        Assert.Equal(
            RegistrationErrors.CategoryOutOfRange,
            RegistrationEligibility.Check(slots, [Candidate(1, category: Fifth)], Catalog, Today, 0).Error);
        Assert.True(RegistrationEligibility.Check(slots, [Candidate(1, category: Fifth)], Catalog, Today, 1).IsSuccess);
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(3, true)]
    [InlineData(-1, false)]
    [InlineData(4, false)]
    public void IsValidCategoryTolerance_IsZeroToThree(int tolerance, bool valid)
    {
        Assert.Equal((0, 3), (RegistrationEligibility.DefaultCategoryTolerance, RegistrationEligibility.MaxCategoryTolerance));
        Assert.Equal(valid, RegistrationEligibility.IsValidCategoryTolerance(tolerance));
    }

    [Theory]
    [InlineData("2008-11-11", true)]   // 18 today
    [InlineData("2008-11-12", false)]  // 17, turns 18 tomorrow
    [InlineData("1986-11-12", true)]   // 39
    [InlineData("1986-11-11", false)]  // 40 today
    [InlineData(null, false)]          // no birth date: the age cannot be proven
    public void Check_Age_IsWholeYearsOnTheDay(string? birthDate, bool eligible)
    {
        EligibilitySlot[] slots = [new(1, null, null, MinAge: 18, MaxAge: 39, Label: null, Required: true)];
        var born = birthDate is null ? (DateOnly?)null : DateOnly.Parse(birthDate, System.Globalization.CultureInfo.InvariantCulture);

        var result = RegistrationEligibility.Check(slots, [Candidate(1, birthDate: born)], Catalog, Today, OneLevel);

        Assert.Equal(eligible, result.IsSuccess);
        if (!eligible)
            Assert.Equal(RegistrationErrors.AgeOutOfRange, result.Error);
    }

    [Fact]
    public void Check_EachSlotUsesItsOwnRules()
    {
        EligibilitySlot[] slots =
        [
            new(1, Male, null, null, null, "Drive", true),
            new(2, Female, null, null, null, "Revés", true),
        ];

        Assert.True(RegistrationEligibility.Check(slots, [Candidate(1, Male), Candidate(2, Female)], Catalog, Today, OneLevel).IsSuccess);
        Assert.Equal(
            RegistrationErrors.GenderMismatch,
            RegistrationEligibility.Check(slots, [Candidate(1, Female), Candidate(2, Male)], Catalog, Today, OneLevel).Error);
    }

    [Theory]
    [InlineData("none", false)]
    [InlineData("mixed", false)]
    [InlineData("female", true)]
    [InlineData("male", true)]
    public void Check_UnspecifiedGender_IsAdmitted_AndNeedsReviewOnlyInAGenderedSlot(string tournamentGender, bool review)
    {
        Guid? gender = tournamentGender switch { "mixed" => Mixed, "female" => Female, "male" => Male, _ => null };
        var slots = RegistrationEligibility.TournamentSlots("doubles", gender, null);
        IReadOnlyList<EligibilityCandidate> candidates = [Candidate(1, Unspecified), Candidate(2, Unspecified)];

        Assert.True(RegistrationEligibility.Check(slots, candidates, Catalog, Today, OneLevel).IsSuccess);
        Assert.Equal(review, RegistrationEligibility.RequiresGenderReview(slots, candidates, Catalog));
    }

    [Fact]
    public void RequiresGenderReview_OnlyForTheUnspecifiedPlayerOfAGenderedSlot()
    {
        EligibilitySlot[] slots =
        [
            new(1, Female, null, null, null, null, true),
            new(2, null, null, null, null, null, true),
        ];

        Assert.False(RegistrationEligibility.RequiresGenderReview(slots, [Candidate(1, Female), Candidate(2, Unspecified)], Catalog));
        Assert.True(RegistrationEligibility.RequiresGenderReview(slots, [Candidate(1, Unspecified), Candidate(2, Male)], Catalog));
    }

    [Theory]
    [InlineData("female")]
    [InlineData("male")]
    public void Check_NoGender_InAGenderedSlot_KeepsTheStrictRule(string tournamentGender)
    {
        var slots = RegistrationEligibility.TournamentSlots("single", tournamentGender == "female" ? Female : Male, null);

        Assert.Equal(RegistrationErrors.GenderMismatch, RegistrationEligibility.Check(slots, [Candidate(1)], Catalog, Today, OneLevel).Error);
        Assert.False(RegistrationEligibility.RequiresGenderReview(slots, [Candidate(1)], Catalog));
    }

    private static EligibilityCandidate Candidate(
        int slot,
        Guid? gender = null,
        Guid? category = null,
        DateOnly? birthDate = null) => new(slot, gender, category, birthDate);
}

/// <summary>Manual payment marks of the backoffice (D5): cash payments are marked paid, then refunded.</summary>
public class RegistrationManualPaymentTests
{
    [Theory]
    [InlineData(RegistrationPaymentStatus.Pending, RegistrationPaymentStatus.Paid)]
    [InlineData(RegistrationPaymentStatus.Failed, RegistrationPaymentStatus.Paid)]
    [InlineData(RegistrationPaymentStatus.Paid, RegistrationPaymentStatus.Refunded)]
    public void CheckManualPayment_AllowsPaidAndRefunded(RegistrationPaymentStatus from, RegistrationPaymentStatus to)
    {
        Assert.True(RegistrationRules.CheckManualPayment(from, to).IsSuccess);
    }

    [Theory]
    [InlineData(RegistrationPaymentStatus.NotRequired, RegistrationPaymentStatus.Paid)]
    [InlineData(RegistrationPaymentStatus.Paid, RegistrationPaymentStatus.Paid)]
    [InlineData(RegistrationPaymentStatus.Refunded, RegistrationPaymentStatus.Paid)]
    [InlineData(RegistrationPaymentStatus.Pending, RegistrationPaymentStatus.Refunded)]
    [InlineData(RegistrationPaymentStatus.Refunded, RegistrationPaymentStatus.Refunded)]
    public void CheckManualPayment_OtherOrigins_AreConflicts(RegistrationPaymentStatus from, RegistrationPaymentStatus to)
    {
        Assert.Equal(RegistrationErrors.InvalidPaymentTransition, RegistrationRules.CheckManualPayment(from, to).Error);
    }

    [Theory]
    [InlineData(RegistrationPaymentStatus.Pending)]
    [InlineData(RegistrationPaymentStatus.Failed)]
    [InlineData(RegistrationPaymentStatus.NotRequired)]
    public void CheckManualPayment_OnlyPaidOrRefundedCanBeMarked(RegistrationPaymentStatus to)
    {
        Assert.Equal(
            RegistrationErrors.InvalidPaymentStatus,
            RegistrationRules.CheckManualPayment(RegistrationPaymentStatus.Paid, to).Error);
    }
}
