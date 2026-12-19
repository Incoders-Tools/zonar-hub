using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ZonarHub.Infrastructure.Persistence.Relational.Rows;

namespace ZonarHub.Infrastructure.Persistence.Relational.Configurations;

internal sealed class UserOrganizationAssignmentConfiguration : IEntityTypeConfiguration<UserOrganizationAssignmentRow>
{
    public void Configure(EntityTypeBuilder<UserOrganizationAssignmentRow> builder)
    {
        builder.ToTable("user_organization_assignments").HasDataClass(DataClass.Tenant);
        builder.HasKey(x => new { x.UserId, x.OrganizationId }).HasName("user_organization_assignments_pkey");

        builder.Property(x => x.UserId).HasColumnName("user_id");
        builder.Property(x => x.OrganizationId).HasColumnName("organization_id");
        builder.Property(x => x.SortOrder).HasColumnName("sort_order");
        builder.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");

        builder.HasOne<UserRow>().WithMany()
            .HasForeignKey(x => x.UserId)
            .HasConstraintName("fk_user_org_assign_user")
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<OrganizationRow>().WithMany()
            .HasForeignKey(x => x.OrganizationId)
            .HasConstraintName("fk_user_org_assign_organization")
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => x.UserId, "ix_user_org_assign_user_id");
        builder.HasIndex(x => x.OrganizationId, "ix_user_org_assign_organization_id");
        builder.HasIndex(x => new { x.UserId, x.SortOrder }, "ix_user_org_assign_sort_order");
    }
}
