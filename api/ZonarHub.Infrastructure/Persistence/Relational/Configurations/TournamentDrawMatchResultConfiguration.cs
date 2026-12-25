using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ZonarHub.Infrastructure.Persistence.Relational.Rows;

namespace ZonarHub.Infrastructure.Persistence.Relational.Configurations;

internal sealed class TournamentDrawMatchResultConfiguration : IEntityTypeConfiguration<TournamentDrawMatchResultRow>
{
    public void Configure(EntityTypeBuilder<TournamentDrawMatchResultRow> builder)
    {
        builder.ToTable("tournament_draw_match_results").HasDataClass(DataClass.Tenant);
        builder.HasKey(x => new { x.DrawId, x.MatchId }).HasName("pk_tournament_draw_match_results");

        builder.Property(x => x.DrawId).HasColumnName("draw_id");
        builder.Property(x => x.MatchId).HasColumnName("match_id").HasMaxLength(64);
        builder.Property(x => x.Status).HasColumnName("status");
        builder.Property(x => x.Sets).HasColumnName("sets").HasJsonTextConversion();
        builder.Property(x => x.WinnerSide).HasColumnName("winner_side");
        builder.Property(x => x.HomeGoals).HasColumnName("home_goals");
        builder.Property(x => x.AwayGoals).HasColumnName("away_goals");
        builder.Property(x => x.HomePenalties).HasColumnName("home_penalties");
        builder.Property(x => x.AwayPenalties).HasColumnName("away_penalties");
        builder.Property(x => x.CourtId).HasColumnName("court_id");
        builder.Property(x => x.CourtName).HasColumnName("court_name").HasMaxLength(200);
        builder.Property(x => x.ScheduledAtUtc).HasColumnName("scheduled_at_utc");
        builder.Property(x => x.StartedAtUtc).HasColumnName("started_at_utc");
        builder.Property(x => x.FinishedAtUtc).HasColumnName("finished_at_utc");
        builder.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
        builder.Property(x => x.UpdatedAtUtc).HasColumnName("updated_at_utc");
        // Audit references without foreign keys: the origin outlives a deleted user or key.
        builder.Property(x => x.OriginChannel).HasColumnName("origin_channel").HasMaxLength(20);
        builder.Property(x => x.OriginUserId).HasColumnName("origin_user_id");
        builder.Property(x => x.OriginApiKeyId).HasColumnName("origin_api_key_id");
        builder.Property(x => x.OriginReference).HasColumnName("origin_reference").HasMaxLength(200);
        builder.Property(x => x.OriginReportedBy).HasColumnName("origin_reported_by").HasMaxLength(200);

        builder.HasOne<TournamentDrawRow>().WithMany()
            .HasForeignKey(x => x.DrawId)
            .HasConstraintName("fk_tournament_draw_match_results_draw")
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<CourtRow>().WithMany()
            .HasForeignKey(x => x.CourtId)
            .HasConstraintName("fk_tournament_draw_match_results_court")
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasIndex(x => x.CourtId, "ix_tournament_draw_match_results_court");
    }
}
