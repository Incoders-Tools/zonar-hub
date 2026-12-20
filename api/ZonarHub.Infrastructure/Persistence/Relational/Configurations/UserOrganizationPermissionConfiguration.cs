using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ZonarHub.Infrastructure.Persistence.Relational.Rows;

namespace ZonarHub.Infrastructure.Persistence.Relational.Configurations;

internal sealed class UserOrganizationPermissionConfiguration : IEntityTypeConfiguration<UserOrganizationPermissionRow>
{
    public void Configure(EntityTypeBuilder<UserOrganizationPermissionRow> builder)
    {
        builder.ToTable("user_organization_permissions").HasDataClass(DataClass.Tenant);
        builder.HasKey(x => new { x.UserId, x.OrganizationId, x.ToolKey }).HasName("user_organization_permissions_pkey");

        builder.Property(x => x.UserId).HasColumnName("user_id");
        builder.Property(x => x.OrganizationId).HasColumnName("organization_id");
        builder.Property(x => x.ToolKey).HasColumnName("tool_key").HasMaxLength(120);
        builder.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
        builder.Property(x => x.UpdatedAtUtc).HasColumnName("updated_at_utc");

        builder.HasOne<UserRow>().WithMany()
            .HasForeignKey(x => x.UserId)
            .HasConstraintName("fk_user_org_permissions_user")
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<OrganizationRow>().WithMany()
            .HasForeignKey(x => x.OrganizationId)
            .HasConstraintName("fk_user_org_permissions_organization")
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<SystemToolRow>().WithMany()
            .HasForeignKey(x => x.ToolKey)
            .HasPrincipalKey(x => x.Key)
            .HasConstraintName("fk_user_org_permissions_tool")
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => x.UserId, "ix_user_org_permissions_user_id");
        builder.HasIndex(x => x.OrganizationId, "ix_user_org_permissions_organization_id");
        builder.HasIndex(x => x.ToolKey, "ix_user_org_permissions_tool_key");
    }
}
