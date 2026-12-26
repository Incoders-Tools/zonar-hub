using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ZonarHub.Infrastructure.Persistence.Relational.Rows;
using ZonarHub.Infrastructure.Persistence.Relational.Seeds;

namespace ZonarHub.Infrastructure.Persistence.Relational.Configurations;

internal sealed class PlanConfiguration : IEntityTypeConfiguration<PlanRow>
{
    public void Configure(EntityTypeBuilder<PlanRow> builder)
    {
        builder.ToTable("plans").HasDataClass(DataClass.System);
        builder.HasKey(x => x.Id).HasName("plans_pkey");

        builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(x => x.Key).HasColumnName("key").HasMaxLength(80);
        builder.Property(x => x.Name).HasColumnName("name").HasMaxLength(120);
        builder.Property(x => x.MaxTournamentsPerMonth).HasColumnName("max_tournaments_per_month");

        builder.HasIndex(x => x.Key, "ux_plans_key").IsUnique();

        builder.HasData(CatalogSeeds.Plans);
    }
}
