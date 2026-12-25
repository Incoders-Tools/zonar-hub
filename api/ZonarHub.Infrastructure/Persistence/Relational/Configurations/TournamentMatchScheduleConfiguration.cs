using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ZonarHub.Infrastructure.Persistence.Relational.Rows;

namespace ZonarHub.Infrastructure.Persistence.Relational.Configurations;

internal sealed class TournamentMatchScheduleConfiguration : IEntityTypeConfiguration<TournamentMatchScheduleRow>
{
    public void Configure(EntityTypeBuilder<TournamentMatchScheduleRow> builder)
    {
        builder.ToTable("tournament_match_schedules").HasDataClass(DataClass.Tenant);
        builder.HasKey(x => new { x.TournamentId, x.MatchId }).HasName("pk_tournament_match_schedules");

        builder.Property(x => x.TournamentId).HasColumnName("tournament_id");
        builder.Property(x => x.MatchId).HasColumnName("match_id").HasMaxLength(64);
        builder.Property(x => x.CourtId).HasColumnName("court_id");
        builder.Property(x => x.Date).HasColumnName("date");
        builder.Property(x => x.StartTime).HasColumnName("start_time");
        builder.Property(x => x.EndTime).HasColumnName("end_time");
        builder.Property(x => x.Locked).HasColumnName("locked");
        builder.Property(x => x.UpdatedAtUtc).HasColumnName("updated_at_utc");

        builder.HasOne<TournamentRow>().WithMany()
            .HasForeignKey(x => x.TournamentId)
            .HasConstraintName("fk_tournament_match_schedules_tournament")
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<CourtRow>().WithMany()
            .HasForeignKey(x => x.CourtId)
            .HasConstraintName("fk_tournament_match_schedules_court")
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => x.CourtId, "ix_tournament_match_schedules_court");
    }
}
