using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ZonarHub.Infrastructure.Persistence.Relational.Rows;

namespace ZonarHub.Infrastructure.Persistence.Relational.Configurations;

internal sealed class UserConfiguration : IEntityTypeConfiguration<UserRow>
{
    public void Configure(EntityTypeBuilder<UserRow> builder)
    {
        builder.ToTable("users").HasDataClass(DataClass.Tenant);
        builder.HasKey(x => x.Id).HasName("users_pkey");

        builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(x => x.Email).HasColumnName("email").HasMaxLength(320);
        builder.Property(x => x.FullName).HasColumnName("full_name").HasMaxLength(200);
        builder.Property(x => x.Phone).HasColumnName("phone");
        builder.Property(x => x.BirthDate).HasColumnName("birth_date");
        builder.Property(x => x.PasswordHash).HasColumnName("password_hash");
        builder.Property(x => x.Role).HasColumnName("role");
        builder.Property(x => x.RoleId).HasColumnName("role_id");
        builder.Property(x => x.TenantId).HasColumnName("tenant_id");
        builder.Property(x => x.OrganizationId).HasColumnName("organization_id");
        builder.Property(x => x.AvatarUrl).HasColumnName("avatar_url");
        builder.Property(x => x.Locale).HasColumnName("locale");
        builder.Property(x => x.DateFormat).HasColumnName("date_format");
        builder.Property(x => x.IsEmailVerified).HasColumnName("is_email_verified");
        builder.Property(x => x.IsActive).HasColumnName("is_active");
        builder.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
        builder.Property(x => x.UpdatedAtUtc).HasColumnName("updated_at_utc");
        builder.Property(x => x.VerificationCode).HasColumnName("verification_code");
        builder.Property(x => x.VerificationCodeExpiresAtUtc).HasColumnName("verification_code_expires_at_utc");
        builder.Property(x => x.PasswordResetToken).HasColumnName("password_reset_token");
        builder.Property(x => x.PasswordResetTokenExpiresAtUtc).HasColumnName("password_reset_token_expires_at_utc");
        builder.Property(x => x.RefreshToken).HasColumnName("refresh_token");
        builder.Property(x => x.RefreshTokenExpiresAtUtc).HasColumnName("refresh_token_expires_at_utc");

        builder.HasOne<TenantRow>().WithMany()
            .HasForeignKey(x => x.TenantId)
            .HasConstraintName("fk_users_tenant")
            .OnDelete(DeleteBehavior.SetNull);
        builder.HasOne<OrganizationRow>().WithMany()
            .HasForeignKey(x => x.OrganizationId)
            .HasConstraintName("fk_users_organization")
            .OnDelete(DeleteBehavior.SetNull);
        builder.HasOne<RoleRow>().WithMany()
            .HasForeignKey(x => x.RoleId)
            .HasConstraintName("fk_users_role")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => x.Email, "ux_users_email").IsUnique();
        builder.HasIndex(x => x.Phone, "ux_users_phone").IsUnique();
        builder.HasIndex(x => x.TenantId, "ix_users_tenant_id");
        builder.HasIndex(x => x.OrganizationId, "ix_users_organization_id");
        builder.HasIndex(x => x.RefreshToken, "ix_users_refresh_token");
        builder.HasIndex(x => x.IsActive, "ix_users_is_active");
        builder.HasIndex(x => x.RoleId, "ix_users_role_id");
    }
}
