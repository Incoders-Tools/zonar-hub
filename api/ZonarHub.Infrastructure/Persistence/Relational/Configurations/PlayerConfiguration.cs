using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ZonarHub.Infrastructure.Persistence.Relational.Rows;

namespace ZonarHub.Infrastructure.Persistence.Relational.Configurations;

internal sealed class PlayerConfiguration : IEntityTypeConfiguration<PlayerRow>
{
    public void Configure(EntityTypeBuilder<PlayerRow> builder)
    {
        builder.ToTable("players").HasDataClass(DataClass.Tenant);
        builder.HasKey(x => x.Id).HasName("players_pkey");

        builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(x => x.OrganizationId).HasColumnName("organization_id");
        builder.Property(x => x.UserId).HasColumnName("user_id");
        builder.Property(x => x.FirstName).HasColumnName("first_name").HasMaxLength(100);
        builder.Property(x => x.LastName).HasColumnName("last_name").HasMaxLength(100);
        builder.Property(x => x.Email).HasColumnName("email").HasMaxLength(254);
        builder.Property(x => x.Phone).HasColumnName("phone").HasMaxLength(40);
        builder.Property(x => x.DocumentId).HasColumnName("document_id").HasMaxLength(40);
        builder.Property(x => x.BirthDate).HasColumnName("birth_date");
        builder.Property(x => x.GenderId).HasColumnName("gender_id");
        builder.Property(x => x.CategoryId).HasColumnName("category_id");
        builder.Property(x => x.Club).HasColumnName("club").HasMaxLength(120);
        builder.Property(x => x.IsActive).HasColumnName("is_active");
        builder.Property(x => x.Status).HasColumnName("status").HasMaxLength(20);
        builder.Property(x => x.PendingSinceUtc).HasColumnName("pending_since_utc");
        builder.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
        builder.Property(x => x.UpdatedAtUtc).HasColumnName("updated_at_utc");

        builder.HasOne<OrganizationRow>().WithMany()
            .HasForeignKey(x => x.OrganizationId)
            .HasConstraintName("fk_players_organization")
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<UserRow>().WithMany()
            .HasForeignKey(x => x.UserId)
            .HasConstraintName("fk_players_user")
            .OnDelete(DeleteBehavior.SetNull);
        builder.HasOne<GenderRow>().WithMany()
            .HasForeignKey(x => x.GenderId)
            .HasConstraintName("fk_players_gender")
            .OnDelete(DeleteBehavior.SetNull);
        builder.HasOne<CategoryRow>().WithMany()
            .HasForeignKey(x => x.CategoryId)
            .HasConstraintName("fk_players_category")
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasIndex(x => new { x.OrganizationId, x.Email }, "ux_players_organization_email").IsUnique();
        builder.HasIndex(x => new { x.OrganizationId, x.DocumentId }, "ux_players_organization_document").IsUnique();
        builder.HasIndex(x => new { x.OrganizationId, x.UserId }, "ux_players_organization_user").IsUnique();
        builder.HasIndex(x => new { x.OrganizationId, x.LastName, x.FirstName }, "ix_players_organization_name");
        builder.HasIndex(x => x.UserId, "ix_players_user");
    }
}
