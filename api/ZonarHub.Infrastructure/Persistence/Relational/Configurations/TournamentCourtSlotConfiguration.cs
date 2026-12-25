using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ZonarHub.Infrastructure.Persistence.Relational.Rows;

namespace ZonarHub.Infrastructure.Persistence.Relational.Configurations;

internal sealed class TournamentCourtSlotConfiguration : IEntityTypeConfiguration<TournamentCourtSlotRow>
{
    public void Configure(EntityTypeBuilder<TournamentCourtSlotRow> builder)
    {
        builder.ToTable("tournament_court_slots").HasDataClass(DataClass.Tenant);
        builder.HasKey(x => x.Id).HasName("pk_tournament_court_slots");

        builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(x => x.TournamentId).HasColumnName("tournament_id");
        builder.Property(x => x.CourtId).HasColumnName("court_id");
        builder.Property(x => x.Date).HasColumnName("date");
        builder.Property(x => x.StartTime).HasColumnName("start_time");
        builder.Property(x => x.EndTime).HasColumnName("end_time");

        builder.HasOne<TournamentRow>().WithMany()
            .HasForeignKey(x => x.TournamentId)
            .HasConstraintName("fk_tournament_court_slots_tournament")
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<CourtRow>().WithMany()
            .HasForeignKey(x => x.CourtId)
            .HasConstraintName("fk_tournament_court_slots_court")
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => new { x.TournamentId, x.Date }, "ix_tournament_court_slots_tournament_date");
        builder.HasIndex(x => x.CourtId, "ix_tournament_court_slots_court");
    }
}
