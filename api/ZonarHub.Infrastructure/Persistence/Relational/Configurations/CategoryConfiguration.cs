using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ZonarHub.Infrastructure.Persistence.Relational.Rows;
using ZonarHub.Infrastructure.Persistence.Relational.Seeds;

namespace ZonarHub.Infrastructure.Persistence.Relational.Configurations;

internal sealed class CategoryConfiguration : IEntityTypeConfiguration<CategoryRow>
{
    public void Configure(EntityTypeBuilder<CategoryRow> builder)
    {
        builder.ToTable("categories").HasDataClass(DataClass.System);
        builder.HasKey(x => x.Id).HasName("categories_pkey");

        builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(x => x.Name).HasColumnName("name").HasMaxLength(120);
        builder.Property(x => x.ShortName).HasColumnName("short_name").HasMaxLength(30);
        builder.Property(x => x.Key).HasColumnName("key").HasMaxLength(60);
        builder.Property(x => x.Level).HasColumnName("level");
        builder.Property(x => x.IsActive).HasColumnName("is_active");
        builder.Property(x => x.SortOrder).HasColumnName("sort_order");
        builder.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
        builder.Property(x => x.UpdatedAtUtc).HasColumnName("updated_at_utc");

        builder.HasIndex(x => x.Key, "categories_key_key").IsUnique();
        builder.HasIndex(x => x.Key, "ix_categories_key");
        builder.HasIndex(x => x.SortOrder, "ix_categories_sort");

        builder.HasData(CatalogSeeds.Categories);
    }
}
