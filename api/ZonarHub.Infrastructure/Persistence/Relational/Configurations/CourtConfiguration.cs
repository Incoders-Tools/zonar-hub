using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ZonarHub.Infrastructure.Persistence.Relational.Rows;

namespace ZonarHub.Infrastructure.Persistence.Relational.Configurations;

internal sealed class CourtConfiguration : IEntityTypeConfiguration<CourtRow>
{
    public void Configure(EntityTypeBuilder<CourtRow> builder)
    {
        builder.ToTable("courts").HasDataClass(DataClass.Tenant);
        builder.HasKey(x => x.Id).HasName("courts_pkey");

        builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(x => x.ComplexId).HasColumnName("complex_id");
        builder.Property(x => x.Name).HasColumnName("name").HasMaxLength(120);
        builder.Property(x => x.IsActive).HasColumnName("is_active");
        builder.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
        builder.Property(x => x.SurfaceType).HasColumnName("surface_type");
        builder.Property(x => x.IsIndoor).HasColumnName("is_indoor");

        builder.HasOne<ComplexRow>().WithMany()
            .HasForeignKey(x => x.ComplexId)
            .HasConstraintName("fk_courts_complex")
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => x.ComplexId, "ix_courts_complex_id");
        builder.HasIndex(x => new { x.ComplexId, x.Name }, "ix_courts_complex_name");
    }
}
