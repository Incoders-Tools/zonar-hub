using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ZonarHub.Domain.Plans;
using ZonarHub.Infrastructure.Persistence.Relational.Rows;

namespace ZonarHub.Infrastructure.Persistence.Relational.Configurations;

internal sealed class OrganizationConfiguration : IEntityTypeConfiguration<OrganizationRow>
{
    public void Configure(EntityTypeBuilder<OrganizationRow> builder)
    {
        builder.ToTable("organizations").HasDataClass(DataClass.Tenant);
        builder.HasKey(x => x.Id).HasName("organizations_pkey");

        builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(x => x.TenantId).HasColumnName("tenant_id");
        builder.Property(x => x.DisplayName).HasColumnName("display_name").HasMaxLength(200);
        builder.Property(x => x.LegalName).HasColumnName("legal_name").HasMaxLength(300);
        builder.Property(x => x.Description).HasColumnName("description");
        builder.Property(x => x.Type).HasColumnName("type");
        builder.Property(x => x.LogoUrl).HasColumnName("logo_url");
        builder.Property(x => x.IsActive).HasColumnName("is_active");
        builder.Property(x => x.CreatedByUserId).HasColumnName("created_by_user_id");
        builder.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
        builder.Property(x => x.UpdatedAtUtc).HasColumnName("updated_at_utc");
        builder.Property(x => x.PublicProfileEnabled).HasColumnName("public_profile_enabled");
        builder.Property(x => x.WebsiteUrl).HasColumnName("website_url").HasMaxLength(500);
        builder.Property(x => x.InstagramUrl).HasColumnName("instagram_url").HasMaxLength(500);
        builder.Property(x => x.FacebookUrl).HasColumnName("facebook_url").HasMaxLength(500);
        builder.Property(x => x.TiktokUrl).HasColumnName("tiktok_url").HasMaxLength(500);
        builder.Property(x => x.YoutubeUrl).HasColumnName("youtube_url").HasMaxLength(500);
        builder.Property(x => x.WhatsappPhone).HasColumnName("whatsapp_phone").HasMaxLength(17);
        builder.Property(x => x.ContactEmail).HasColumnName("contact_email").HasMaxLength(254);

        // The default assigns the initial plan to the rows that exist when the column is added and to any insert
        // without a plan; the domain always sets one.
        builder.Property(x => x.PlanId).HasColumnName("plan_id").HasDefaultValue(Plan.InitialId.Value);
        builder.HasOne<PlanRow>().WithMany()
            .HasForeignKey(x => x.PlanId)
            .HasConstraintName("fk_organizations_plan")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => x.TenantId, "idx_organizations_tenant_id");
        builder.HasIndex(x => x.Type, "idx_organizations_type");
        builder.HasIndex(x => x.IsActive, "idx_organizations_is_active");
        builder.HasIndex(x => new { x.TenantId, x.IsActive }, "idx_organizations_tenant_active");
        builder.HasIndex(x => x.PlanId, "idx_organizations_plan_id");
    }
}
