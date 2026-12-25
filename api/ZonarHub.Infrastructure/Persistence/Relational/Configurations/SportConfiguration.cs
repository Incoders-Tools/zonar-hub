using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ZonarHub.Infrastructure.Persistence.Relational.Rows;
using ZonarHub.Infrastructure.Persistence.Relational.Seeds;

namespace ZonarHub.Infrastructure.Persistence.Relational.Configurations;

internal sealed class SportConfiguration : IEntityTypeConfiguration<SportRow>
{
    public void Configure(EntityTypeBuilder<SportRow> builder)
    {
        builder.ToTable("sports").HasDataClass(DataClass.System);
        builder.HasKey(x => x.Id).HasName("sports_pkey");

        builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(x => x.Name).HasColumnName("name").HasMaxLength(120);
        builder.Property(x => x.Key).HasColumnName("key").HasMaxLength(80);
        builder.Property(x => x.Icon).HasColumnName("icon");
        builder.Property(x => x.IconSource).HasColumnName("icon_source");
        builder.Property(x => x.ModalityIds).HasColumnName("modality_ids").HasGuidListJsonConversion();
        builder.Property(x => x.SortOrder).HasColumnName("sort_order");
        builder.Property(x => x.ScoringKind).HasColumnName("scoring_kind").HasMaxLength(20).HasDefaultValue("sets");
        builder.Property(x => x.IsActive).HasColumnName("is_active");
        builder.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
        builder.Property(x => x.UpdatedAtUtc).HasColumnName("updated_at_utc");

        builder.HasIndex(x => x.Key, "sports_key_key").IsUnique();
        builder.HasIndex(x => x.Key, "idx_sports_key");
        builder.HasIndex(x => new { x.IsActive, x.SortOrder }, "idx_sports_active_sort");

        builder.HasData(CatalogSeeds.Sports);
    }
}
