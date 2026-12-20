using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ZonarHub.Infrastructure.Persistence.Relational.Rows;

namespace ZonarHub.Infrastructure.Persistence.Relational.Configurations;

internal sealed class EligibilityProfileConfiguration : IEntityTypeConfiguration<EligibilityProfileRow>
{
    public void Configure(EntityTypeBuilder<EligibilityProfileRow> builder)
    {
        builder.ToTable("tournament_eligibility_profiles").HasDataClass(DataClass.Tenant);
        builder.HasKey(x => x.Id).HasName("tournament_eligibility_profiles_pkey");

        builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(x => x.OrganizationId).HasColumnName("organization_id");
        builder.Property(x => x.Name).HasColumnName("name").HasMaxLength(120);
        builder.Property(x => x.NameNormalized).HasColumnName("name_normalized").HasMaxLength(120);
        builder.Property(x => x.Description).HasColumnName("description").HasMaxLength(500);
        builder.Property(x => x.IsActive).HasColumnName("is_active");
        builder.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
        builder.Property(x => x.UpdatedAtUtc).HasColumnName("updated_at_utc");

        builder.HasOne<OrganizationRow>().WithMany()
            .HasForeignKey(x => x.OrganizationId)
            .HasConstraintName("fk_tournament_eligibility_profiles_organization")
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => new { x.OrganizationId, x.NameNormalized }, "ux_tournament_eligibility_profiles_organization_name")
            .IsUnique();
    }
}
