using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ZonarHub.Infrastructure.Persistence.Relational.Rows;
using ZonarHub.Infrastructure.Persistence.Relational.Seeds;

namespace ZonarHub.Infrastructure.Persistence.Relational.Configurations;

internal sealed class GenderConfiguration : IEntityTypeConfiguration<GenderRow>
{
    public void Configure(EntityTypeBuilder<GenderRow> builder)
    {
        builder.ToTable("genders").HasDataClass(DataClass.System);
        builder.HasKey(x => x.Id).HasName("genders_pkey");

        builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(x => x.Name).HasColumnName("name").HasMaxLength(100);
        builder.Property(x => x.Key).HasColumnName("key").HasMaxLength(50);
        builder.Property(x => x.IsActive).HasColumnName("is_active");
        builder.Property(x => x.SortOrder).HasColumnName("sort_order");
        builder.Property(x => x.AppliesToPlayers).HasColumnName("applies_to_players");
        builder.Property(x => x.AppliesToTournaments).HasColumnName("applies_to_tournaments");
        builder.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
        builder.Property(x => x.UpdatedAtUtc).HasColumnName("updated_at_utc");

        builder.HasIndex(x => x.Key, "genders_key_key").IsUnique();
        builder.HasIndex(x => x.Key, "ix_genders_key");
        builder.HasIndex(x => x.SortOrder, "ix_genders_sort");

        builder.HasData(CatalogSeeds.Genders);
    }
}
