using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ZonarHub.Infrastructure.Persistence.Relational.Rows;
using ZonarHub.Infrastructure.Persistence.Relational.Seeds;

namespace ZonarHub.Infrastructure.Persistence.Relational.Configurations;

internal sealed class SystemModuleConfiguration : IEntityTypeConfiguration<SystemModuleRow>
{
    public void Configure(EntityTypeBuilder<SystemModuleRow> builder)
    {
        builder.ToTable("system_modules").HasDataClass(DataClass.System);
        builder.HasKey(x => x.Id).HasName("system_modules_pkey");

        builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(x => x.Key).HasColumnName("key").HasMaxLength(80);
        builder.Property(x => x.LabelKey).HasColumnName("label_key").HasMaxLength(180);
        builder.Property(x => x.SortOrder).HasColumnName("sort_order");
        builder.Property(x => x.IsActive).HasColumnName("is_active");
        builder.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
        builder.Property(x => x.UpdatedAtUtc).HasColumnName("updated_at_utc");

        builder.HasIndex(x => x.Key, "system_modules_key_key").IsUnique();
        builder.HasIndex(x => x.SortOrder, "ix_system_modules_sort_order");

        builder.HasData(CatalogSeeds.SystemModules);
    }
}
