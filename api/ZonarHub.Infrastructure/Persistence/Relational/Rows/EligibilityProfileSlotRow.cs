namespace ZonarHub.Infrastructure.Persistence.Relational.Rows;

/// <summary>
/// Row of <c>tournament_eligibility_profile_slots</c>: a participant slot of an eligibility profile.
/// </summary>
public sealed class EligibilityProfileSlotRow
{
    public Guid ProfileId { get; set; }

    public int SlotNumber { get; set; }

    public Guid? GenderId { get; set; }

    public Guid? CategoryId { get; set; }

    public int? MinAge { get; set; }

    public int? MaxAge { get; set; }

    public string? Label { get; set; }

    public bool Required { get; set; }
}
