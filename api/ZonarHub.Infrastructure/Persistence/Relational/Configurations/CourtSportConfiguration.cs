using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ZonarHub.Infrastructure.Persistence.Relational.Rows;

namespace ZonarHub.Infrastructure.Persistence.Relational.Configurations;

internal sealed class CourtSportConfiguration : IEntityTypeConfiguration<CourtSportRow>
{
    public void Configure(EntityTypeBuilder<CourtSportRow> builder)
    {
        builder.ToTable("court_sports").HasDataClass(DataClass.Tenant);
        builder.HasKey(x => new { x.CourtId, x.SportId }).HasName("court_sports_pkey");

        builder.Property(x => x.CourtId).HasColumnName("court_id");
        builder.Property(x => x.SportId).HasColumnName("sport_id");

        builder.HasOne<CourtRow>().WithMany()
            .HasForeignKey(x => x.CourtId)
            .HasConstraintName("court_sports_court_id_fkey")
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<SportRow>().WithMany()
            .HasForeignKey(x => x.SportId)
            .HasConstraintName("court_sports_sport_id_fkey")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => x.SportId, "court_sports_sport_id_idx");
    }
}
