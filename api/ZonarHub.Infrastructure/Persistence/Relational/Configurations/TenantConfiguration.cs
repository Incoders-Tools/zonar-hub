using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ZonarHub.Infrastructure.Persistence.Relational.Rows;

namespace ZonarHub.Infrastructure.Persistence.Relational.Configurations;

internal sealed class TenantConfiguration : IEntityTypeConfiguration<TenantRow>
{
    public void Configure(EntityTypeBuilder<TenantRow> builder)
    {
        builder.ToTable("tenants").HasDataClass(DataClass.Tenant);
        builder.HasKey(x => x.Id).HasName("tenants_pkey");

        builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(x => x.Name).HasColumnName("name").HasMaxLength(200);
        builder.Property(x => x.Key).HasColumnName("key").HasMaxLength(120);
        builder.Property(x => x.ContactEmail).HasColumnName("contact_email").HasMaxLength(320);
        builder.Property(x => x.PlanType).HasColumnName("plan_type");
        builder.Property(x => x.IsActive).HasColumnName("is_active");
        builder.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
        builder.Property(x => x.UpdatedAtUtc).HasColumnName("updated_at_utc");

        builder.HasIndex(x => x.Key, "ux_tenants_key").IsUnique();
        builder.HasIndex(x => x.ContactEmail, "ux_tenants_contact_email").IsUnique();
        builder.HasIndex(x => x.IsActive, "ix_tenants_is_active");
    }
}
