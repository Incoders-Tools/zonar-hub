using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ZonarHub.Infrastructure.Persistence.Relational.Rows;
using ZonarHub.Infrastructure.Persistence.Relational.Seeds;

namespace ZonarHub.Infrastructure.Persistence.Relational.Configurations;

internal sealed class EmailTemplateConfiguration : IEntityTypeConfiguration<EmailTemplateRow>
{
    public void Configure(EntityTypeBuilder<EmailTemplateRow> builder)
    {
        builder.ToTable("email_templates").HasDataClass(DataClass.System);
        builder.HasKey(x => x.Id).HasName("email_templates_pkey");

        builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(x => x.Key).HasColumnName("key").HasMaxLength(120);
        builder.Property(x => x.Subject).HasColumnName("subject").HasMaxLength(300);
        builder.Property(x => x.HtmlBody).HasColumnName("html_body");
        builder.Property(x => x.Description).HasColumnName("description");
        builder.Property(x => x.IsActive).HasColumnName("is_active");
        builder.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
        builder.Property(x => x.UpdatedAtUtc).HasColumnName("updated_at_utc");

        builder.HasIndex(x => x.Key, "ux_email_templates_key").IsUnique();
        builder.HasIndex(x => x.IsActive, "ix_email_templates_is_active");

        builder.HasData(CatalogSeeds.EmailTemplates);
    }
}
