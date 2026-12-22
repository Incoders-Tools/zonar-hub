using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ZonarHub.Infrastructure.Persistence.Relational.Rows;
using ZonarHub.Infrastructure.Persistence.Relational.Seeds;

namespace ZonarHub.Infrastructure.Persistence.Relational.Configurations;

internal sealed class TournamentRuleConfiguration : IEntityTypeConfiguration<TournamentRuleRow>
{
    public void Configure(EntityTypeBuilder<TournamentRuleRow> builder)
    {
        builder.ToTable("tournament_rules").HasDataClass(DataClass.System);
        builder.HasKey(x => x.Id).HasName("tournament_rules_pkey");

        builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(x => x.Name).HasColumnName("name").HasMaxLength(160);
        builder.Property(x => x.NameEs).HasColumnName("name_es").HasMaxLength(160);
        builder.Property(x => x.NameEn).HasColumnName("name_en").HasMaxLength(160);
        builder.Property(x => x.NamePt).HasColumnName("name_pt").HasMaxLength(160);
        builder.Property(x => x.DescriptionEs).HasColumnName("description_es");
        builder.Property(x => x.DescriptionEn).HasColumnName("description_en");
        builder.Property(x => x.DescriptionPt).HasColumnName("description_pt");
        builder.Property(x => x.SortOrder).HasColumnName("sort_order");
        builder.Property(x => x.IsActive).HasColumnName("is_active");
        builder.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
        builder.Property(x => x.UpdatedAtUtc).HasColumnName("updated_at_utc");

        builder.HasIndex(x => new { x.IsActive, x.SortOrder }, "ix_tournament_rules_active_sort");

        builder.HasData(CatalogSeeds.TournamentRules);
    }
}
