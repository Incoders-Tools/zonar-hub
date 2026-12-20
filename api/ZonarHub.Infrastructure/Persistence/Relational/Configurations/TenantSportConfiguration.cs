using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ZonarHub.Infrastructure.Persistence.Relational.Rows;

namespace ZonarHub.Infrastructure.Persistence.Relational.Configurations;

internal sealed class TenantSportConfiguration : IEntityTypeConfiguration<TenantSportRow>
{
    public void Configure(EntityTypeBuilder<TenantSportRow> builder)
    {
        builder.ToTable("tenant_sports").HasDataClass(DataClass.Tenant);
        builder.HasKey(x => new { x.TenantId, x.SportId }).HasName("tenant_sports_pkey");

        builder.Property(x => x.TenantId).HasColumnName("tenant_id");
        builder.Property(x => x.SportId).HasColumnName("sport_id");
        builder.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");

        // The tenant has no foreign key, as in the original schema.
        builder.HasOne<SportRow>().WithMany()
            .HasForeignKey(x => x.SportId)
            .HasConstraintName("fk_tenant_sports_sport")
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => x.TenantId, "idx_tenant_sports_tenant");
        builder.HasIndex(x => x.SportId, "idx_tenant_sports_sport");
    }
}
