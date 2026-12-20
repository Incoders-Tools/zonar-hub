using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ZonarHub.Infrastructure.Persistence.Relational.Rows;

namespace ZonarHub.Infrastructure.Persistence.Relational.Configurations;

internal sealed class ComplexConfiguration : IEntityTypeConfiguration<ComplexRow>
{
    public void Configure(EntityTypeBuilder<ComplexRow> builder)
    {
        builder.ToTable("complexes").HasDataClass(DataClass.Tenant);
        builder.HasKey(x => x.Id).HasName("complexes_pkey");

        builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(x => x.OrganizationId).HasColumnName("organization_id");
        builder.Property(x => x.Name).HasColumnName("name").HasMaxLength(200);
        builder.Property(x => x.Address).HasColumnName("address").HasMaxLength(400);
        builder.Property(x => x.Location).HasColumnName("location");
        builder.Property(x => x.IsActive).HasColumnName("is_active");
        builder.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
        builder.Property(x => x.UpdatedAtUtc).HasColumnName("updated_at_utc");
        builder.Property(x => x.Key).HasColumnName("key").HasMaxLength(100);
        builder.Property(x => x.SortOrder).HasColumnName("sort_order");
        builder.Property(x => x.Preponderance).HasColumnName("preponderance");
        builder.Property(x => x.Description).HasColumnName("description").HasMaxLength(500);
        builder.Property(x => x.LogoImagePath).HasColumnName("logo_image_path");
        builder.Property(x => x.CoverImagePath).HasColumnName("cover_image_path");
        builder.Property(x => x.LayoutDiagramPath).HasColumnName("layout_diagram_path");

        builder.HasOne<OrganizationRow>().WithMany()
            .HasForeignKey(x => x.OrganizationId)
            .HasConstraintName("fk_complexes_organization")
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => x.OrganizationId, "ix_complexes_organization_id");
        builder.HasIndex(x => x.IsActive, "ix_complexes_is_active");
        builder.HasIndex(x => new { x.OrganizationId, x.Key }, "ix_complexes_key_org").IsUnique();
    }
}
