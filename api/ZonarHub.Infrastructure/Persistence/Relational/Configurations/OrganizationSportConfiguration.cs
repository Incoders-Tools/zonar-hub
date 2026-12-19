using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ZonarHub.Infrastructure.Persistence.Relational.Rows;

namespace ZonarHub.Infrastructure.Persistence.Relational.Configurations;

internal sealed class OrganizationSportConfiguration : IEntityTypeConfiguration<OrganizationSportRow>
{
    public void Configure(EntityTypeBuilder<OrganizationSportRow> builder)
    {
        builder.ToTable("organization_sports").HasDataClass(DataClass.Tenant);
        builder.HasKey(x => new { x.OrganizationId, x.SportId }).HasName("organization_sports_pkey");

        builder.Property(x => x.OrganizationId).HasColumnName("organization_id");
        builder.Property(x => x.SportId).HasColumnName("sport_id");
        builder.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");

        builder.HasOne<OrganizationRow>().WithMany()
            .HasForeignKey(x => x.OrganizationId)
            .HasConstraintName("fk_organization_sports_org")
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<SportRow>().WithMany()
            .HasForeignKey(x => x.SportId)
            .HasConstraintName("fk_organization_sports_sport")
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => x.OrganizationId, "idx_organization_sports_org");
        builder.HasIndex(x => x.SportId, "idx_organization_sports_sport");
    }
}
