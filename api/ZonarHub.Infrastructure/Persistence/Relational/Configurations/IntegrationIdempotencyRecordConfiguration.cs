using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ZonarHub.Infrastructure.Persistence.Relational.Rows;

namespace ZonarHub.Infrastructure.Persistence.Relational.Configurations;

internal sealed class IntegrationIdempotencyRecordConfiguration : IEntityTypeConfiguration<IntegrationIdempotencyRecordRow>
{
    public void Configure(EntityTypeBuilder<IntegrationIdempotencyRecordRow> builder)
    {
        builder.ToTable("integration_idempotency_records").HasDataClass(DataClass.Tenant);
        builder.HasKey(x => new { x.ApiKeyId, x.IdempotencyKey }).HasName("pk_integration_idempotency_records");

        builder.Property(x => x.ApiKeyId).HasColumnName("api_key_id");
        builder.Property(x => x.IdempotencyKey).HasColumnName("idempotency_key").HasMaxLength(255);
        builder.Property(x => x.RequestHash).HasColumnName("request_hash").HasMaxLength(64);
        builder.Property(x => x.StatusCode).HasColumnName("status_code");
        builder.Property(x => x.ResponseJson).HasColumnName("response_json");
        builder.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
        builder.Property(x => x.ExpiresAtUtc).HasColumnName("expires_at_utc");

        builder.HasOne<OrganizationApiKeyRow>().WithMany()
            .HasForeignKey(x => x.ApiKeyId)
            .HasConstraintName("fk_integration_idempotency_records_api_key")
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => x.ExpiresAtUtc, "ix_integration_idempotency_records_expires_at");
    }
}
