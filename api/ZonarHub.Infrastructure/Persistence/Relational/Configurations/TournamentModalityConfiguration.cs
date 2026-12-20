using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ZonarHub.Infrastructure.Persistence.Relational.Rows;
using ZonarHub.Infrastructure.Persistence.Relational.Seeds;

namespace ZonarHub.Infrastructure.Persistence.Relational.Configurations;

internal sealed class TournamentModalityConfiguration : IEntityTypeConfiguration<TournamentModalityRow>
{
    public void Configure(EntityTypeBuilder<TournamentModalityRow> builder)
    {
        builder.ToTable("tournament_modalities").HasDataClass(DataClass.System);
        builder.HasKey(x => x.Id).HasName("tournament_modalities_pkey");

        builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(x => x.NameEs).HasColumnName("name_es").HasMaxLength(120);
        builder.Property(x => x.NameEn).HasColumnName("name_en").HasMaxLength(120);
        builder.Property(x => x.NamePt).HasColumnName("name_pt").HasMaxLength(120);
        builder.Property(x => x.Key).HasColumnName("key").HasMaxLength(80);
        builder.Property(x => x.SortOrder).HasColumnName("sort_order");
        builder.Property(x => x.IsActive).HasColumnName("is_active");
        builder.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
        builder.Property(x => x.UpdatedAtUtc).HasColumnName("updated_at_utc");

        builder.HasIndex(x => x.Key, "tournament_modalities_key_key").IsUnique();
        builder.HasIndex(x => x.Key, "ix_tournament_modalities_key");
        builder.HasIndex(x => new { x.IsActive, x.SortOrder }, "ix_tournament_modalities_active_sort");

        builder.HasData(CatalogSeeds.TournamentModalities);
    }
}
