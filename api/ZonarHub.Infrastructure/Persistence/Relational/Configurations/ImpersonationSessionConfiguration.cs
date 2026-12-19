using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ZonarHub.Infrastructure.Persistence.Relational.Rows;

namespace ZonarHub.Infrastructure.Persistence.Relational.Configurations;

internal sealed class ImpersonationSessionConfiguration : IEntityTypeConfiguration<ImpersonationSessionRow>
{
    public void Configure(EntityTypeBuilder<ImpersonationSessionRow> builder)
    {
        builder.ToTable("impersonation_sessions").HasDataClass(DataClass.Audit);
        builder.HasKey(x => x.Id).HasName("impersonation_sessions_pkey");

        builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(x => x.RealUserId).HasColumnName("real_user_id");
        builder.Property(x => x.TargetUserId).HasColumnName("target_user_id");
        builder.Property(x => x.StartedAt).HasColumnName("started_at");
        builder.Property(x => x.ExpiresAt).HasColumnName("expires_at");
        builder.Property(x => x.RevokedAt).HasColumnName("revoked_at");
        builder.Property(x => x.TenantId).HasColumnName("tenant_id");
        builder.Property(x => x.Reason).HasColumnName("reason").HasMaxLength(500);

        builder.HasIndex(x => x.RealUserId, "ix_impersonation_sessions_real_user_id");
        builder.HasIndex(x => x.TargetUserId, "ix_impersonation_sessions_target_user_id");
        builder.HasIndex(x => x.ExpiresAt, "ix_impersonation_sessions_expires_at").IsDescending();
    }
}
