using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ZonarHub.Infrastructure.Persistence.Relational.Rows;
using ZonarHub.Infrastructure.Persistence.Relational.Seeds;

namespace ZonarHub.Infrastructure.Persistence.Relational.Configurations;

internal sealed class RoleConfiguration : IEntityTypeConfiguration<RoleRow>
{
    public void Configure(EntityTypeBuilder<RoleRow> builder)
    {
        builder.ToTable("roles").HasDataClass(DataClass.System);
        builder.HasKey(x => x.Id).HasName("roles_pkey");

        builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(x => x.Name).HasColumnName("name").HasMaxLength(50);
        builder.Property(x => x.Description).HasColumnName("description").HasMaxLength(500);
        builder.Property(x => x.IsActive).HasColumnName("is_active");
        builder.Property(x => x.IsSystem).HasColumnName("is_system");
        builder.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
        builder.Property(x => x.UpdatedAtUtc).HasColumnName("updated_at_utc");

        builder.HasIndex(x => x.Name, "ux_roles_name").IsUnique();
        builder.HasIndex(x => x.IsActive, "ix_roles_is_active");

        builder.HasData(CatalogSeeds.Roles);
    }
}
