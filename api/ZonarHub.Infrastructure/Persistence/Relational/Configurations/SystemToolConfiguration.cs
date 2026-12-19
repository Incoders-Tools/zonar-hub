using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ZonarHub.Infrastructure.Persistence.Relational.Rows;
using ZonarHub.Infrastructure.Persistence.Relational.Seeds;

namespace ZonarHub.Infrastructure.Persistence.Relational.Configurations;

internal sealed class SystemToolConfiguration : IEntityTypeConfiguration<SystemToolRow>
{
    public void Configure(EntityTypeBuilder<SystemToolRow> builder)
    {
        builder.ToTable("system_tools").HasDataClass(DataClass.System);
        builder.HasKey(x => x.Id).HasName("system_tools_pkey");

        // Permissions reference tools by key, so the key is an alternate key.
        builder.HasAlternateKey(x => x.Key).HasName("system_tools_key_key");

        builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(x => x.Key).HasColumnName("key").HasMaxLength(120);
        builder.Property(x => x.ModuleId).HasColumnName("module_id");
        builder.Property(x => x.LabelKey).HasColumnName("label_key").HasMaxLength(180);
        builder.Property(x => x.Route).HasColumnName("route");
        builder.Property(x => x.SortOrder).HasColumnName("sort_order");
        builder.Property(x => x.IsSystemAdminOnly).HasColumnName("is_system_admin_only");
        builder.Property(x => x.IsActive).HasColumnName("is_active");
        builder.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
        builder.Property(x => x.UpdatedAtUtc).HasColumnName("updated_at_utc");

        builder.HasOne<SystemModuleRow>().WithMany()
            .HasForeignKey(x => x.ModuleId)
            .HasConstraintName("fk_system_tools_module")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => x.ModuleId, "ix_system_tools_module_id");
        builder.HasIndex(x => new { x.ModuleId, x.SortOrder }, "ix_system_tools_sort_order");
        builder.HasIndex(x => x.IsSystemAdminOnly, "ix_system_tools_system_admin_only");

        builder.HasData(CatalogSeeds.SystemTools);
    }
}
