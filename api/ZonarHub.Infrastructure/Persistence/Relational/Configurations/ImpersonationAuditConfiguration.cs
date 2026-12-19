using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ZonarHub.Infrastructure.Persistence.Relational.Rows;

namespace ZonarHub.Infrastructure.Persistence.Relational.Configurations;

internal sealed class ImpersonationAuditConfiguration : IEntityTypeConfiguration<ImpersonationAuditRow>
{
    public void Configure(EntityTypeBuilder<ImpersonationAuditRow> builder)
    {
        builder.ToTable("impersonation_audit").HasDataClass(DataClass.Audit);
        builder.HasKey(x => x.Id).HasName("impersonation_audit_pkey");

        builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(x => x.SessionId).HasColumnName("session_id");
        builder.Property(x => x.RealUserId).HasColumnName("real_user_id");
        builder.Property(x => x.EffectiveUserId).HasColumnName("effective_user_id");
        builder.Property(x => x.Method).HasColumnName("method");
        builder.Property(x => x.Path).HasColumnName("path");
        builder.Property(x => x.Status).HasColumnName("status");
        builder.Property(x => x.Ip).HasColumnName("ip");
        builder.Property(x => x.UserAgent).HasColumnName("user_agent");
        builder.Property(x => x.OccurredAt).HasColumnName("occurred_at");
        builder.Property(x => x.EventType).HasColumnName("event_type");

        builder.HasOne<ImpersonationSessionRow>().WithMany()
            .HasForeignKey(x => x.SessionId)
            .HasConstraintName("impersonation_audit_session_id_fkey")
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasIndex(x => x.SessionId, "ix_impersonation_audit_session_id");
        builder.HasIndex(x => x.RealUserId, "ix_impersonation_audit_real_user_id");
        builder.HasIndex(x => x.EffectiveUserId, "ix_impersonation_audit_effective_user_id");
        builder.HasIndex(x => x.OccurredAt, "ix_impersonation_audit_occurred_at_desc").IsDescending();
    }
}
