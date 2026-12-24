using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ZonarHub.Infrastructure.Persistence.Relational.Rows;

namespace ZonarHub.Infrastructure.Persistence.Relational.Configurations;

internal sealed class OrganizationApiKeyConfiguration : IEntityTypeConfiguration<OrganizationApiKeyRow>
{
    public void Configure(EntityTypeBuilder<OrganizationApiKeyRow> builder)
    {
        builder.ToTable("organization_api_keys").HasDataClass(DataClass.Tenant);
        builder.HasKey(x => x.Id).HasName("pk_organization_api_keys");

        builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(x => x.OrganizationId).HasColumnName("organization_id");
        builder.Property(x => x.Name).HasColumnName("name").HasMaxLength(100);
        builder.Property(x => x.ActiveNameNormalized).HasColumnName("active_name_normalized").HasMaxLength(100);
        builder.Property(x => x.Prefix).HasColumnName("prefix").HasMaxLength(32);
        builder.Property(x => x.SecretHash).HasColumnName("secret_hash").HasMaxLength(64);
        builder.Property(x => x.Scopes).HasColumnName("scopes").HasMaxLength(200);
        builder.Property(x => x.CreatedByUserId).HasColumnName("created_by_user_id");
        builder.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
        builder.Property(x => x.LastUsedAtUtc).HasColumnName("last_used_at_utc");
        builder.Property(x => x.RevokedAtUtc).HasColumnName("revoked_at_utc");

        builder.HasOne<OrganizationRow>().WithMany()
            .HasForeignKey(x => x.OrganizationId)
            .HasConstraintName("fk_organization_api_keys_organization")
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => x.Prefix, "ux_organization_api_keys_prefix").IsUnique();
        builder.HasIndex(x => new { x.OrganizationId, x.ActiveNameNormalized }, "ux_organization_api_keys_organization_active_name")
            .IsUnique();
    }
}
