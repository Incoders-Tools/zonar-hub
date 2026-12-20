namespace ZonarHub.Infrastructure.Persistence.Relational.Rows;

/// <summary>
/// Row of <c>tournament_registration_participants</c>: a player in a registration slot.
/// </summary>
public sealed class TournamentRegistrationParticipantRow
{
    public Guid RegistrationId { get; set; }

    public int SlotNumber { get; set; }

    public Guid TournamentId { get; set; }

    /// <summary>Equals <see cref="TournamentId"/> while the registration is active, otherwise null; set by the API.</summary>
    public Guid? ActiveTournamentId { get; set; }

    public Guid PlayerId { get; set; }
}
