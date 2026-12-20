using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ZonarHub.Infrastructure.Persistence.Relational.Rows;

namespace ZonarHub.Infrastructure.Persistence.Relational.Configurations;

internal sealed class SystemSettingConfiguration : IEntityTypeConfiguration<SystemSettingRow>
{
    public void Configure(EntityTypeBuilder<SystemSettingRow> builder)
    {
        builder.ToTable("system_settings").HasDataClass(DataClass.Configuration);
        builder.HasKey(x => x.Id).HasName("system_settings_pkey");

        builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(x => x.Key).HasColumnName("key").HasMaxLength(160);
        builder.Property(x => x.Value).HasColumnName("value");
        builder.Property(x => x.Scope).HasColumnName("scope");
        builder.Property(x => x.TenantId).HasColumnName("tenant_id");
        builder.Property(x => x.UserId).HasColumnName("user_id");

        // lower(key) (at most 160) | scope | tenant id or empty (36) | user id or empty (36).
        builder.Property(x => x.OwnerScopeKey).HasColumnName("owner_scope_key").HasMaxLength(256);
        builder.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
        builder.Property(x => x.UpdatedAtUtc).HasColumnName("updated_at_utc");

        builder.HasOne<TenantRow>().WithMany()
            .HasForeignKey(x => x.TenantId)
            .HasConstraintName("fk_system_settings_tenant")
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<UserRow>().WithMany()
            .HasForeignKey(x => x.UserId)
            .HasConstraintName("fk_system_settings_user")
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => x.OwnerScopeKey, "ux_system_settings_scope_key_owner").IsUnique();
        builder.HasIndex(x => x.Scope, "ix_system_settings_scope");
        builder.HasIndex(x => x.TenantId, "ix_system_settings_tenant");
        builder.HasIndex(x => x.UserId, "ix_system_settings_user");
    }
}
