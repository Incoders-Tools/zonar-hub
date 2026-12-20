using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ZonarHub.Infrastructure.Persistence.Relational.Rows;

namespace ZonarHub.Infrastructure.Persistence.Relational.Configurations;

internal sealed class TournamentRegistrationParticipantConfiguration
    : IEntityTypeConfiguration<TournamentRegistrationParticipantRow>
{
    public void Configure(EntityTypeBuilder<TournamentRegistrationParticipantRow> builder)
    {
        builder.ToTable("tournament_registration_participants").HasDataClass(DataClass.Tenant);
        builder.HasKey(x => new { x.RegistrationId, x.SlotNumber }).HasName("pk_tournament_registration_participants");

        builder.Property(x => x.RegistrationId).HasColumnName("registration_id");
        builder.Property(x => x.SlotNumber).HasColumnName("slot_number");
        builder.Property(x => x.TournamentId).HasColumnName("tournament_id");
        builder.Property(x => x.ActiveTournamentId).HasColumnName("active_tournament_id");
        builder.Property(x => x.PlayerId).HasColumnName("player_id");

        builder.HasOne<TournamentRegistrationRow>().WithMany()
            .HasForeignKey(x => x.RegistrationId)
            .HasConstraintName("fk_tournament_registration_participants_registration")
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<PlayerRow>().WithMany()
            .HasForeignKey(x => x.PlayerId)
            .HasConstraintName("fk_tournament_registration_participants_player")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.RegistrationId, x.PlayerId }, "ux_tournament_registration_participants_player")
            .IsUnique();

        // A player holds one active registration per tournament: inactive rows carry a null active_tournament_id.
        builder.HasIndex(x => new { x.ActiveTournamentId, x.PlayerId }, "ux_tournament_registration_participants_active_player")
            .IsUnique();
        builder.HasIndex(x => x.PlayerId, "ix_tournament_registration_participants_player");
    }
}
