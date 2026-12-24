using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ZonarHub.Infrastructure.Persistence.Relational.Rows;

namespace ZonarHub.Infrastructure.Persistence.Relational.Configurations;

internal sealed class TeamConfiguration : IEntityTypeConfiguration<TeamRow>
{
    public void Configure(EntityTypeBuilder<TeamRow> builder)
    {
        builder.ToTable("teams").HasDataClass(DataClass.Tenant);
        builder.HasKey(x => x.Id).HasName("teams_pkey");

        builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(x => x.OrganizationId).HasColumnName("organization_id");
        builder.Property(x => x.SportId).HasColumnName("sport_id");
        builder.Property(x => x.Name).HasColumnName("name").HasMaxLength(120);
        builder.Property(x => x.NameNormalized).HasColumnName("name_normalized").HasMaxLength(120);
        builder.Property(x => x.CategoryId).HasColumnName("category_id");
        builder.Property(x => x.LogoUrl).HasColumnName("logo_url").HasMaxLength(500);
        builder.Property(x => x.Notes).HasColumnName("notes").HasMaxLength(2000);
        builder.Property(x => x.IsActive).HasColumnName("is_active");
        builder.Property(x => x.Status).HasColumnName("status").HasMaxLength(20);
        builder.Property(x => x.PendingSinceUtc).HasColumnName("pending_since_utc");
        builder.Property(x => x.CaptainPlayerId).HasColumnName("captain_player_id");
        builder.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
        builder.Property(x => x.UpdatedAtUtc).HasColumnName("updated_at_utc");

        builder.HasOne<OrganizationRow>().WithMany()
            .HasForeignKey(x => x.OrganizationId)
            .HasConstraintName("fk_teams_organization")
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<SportRow>().WithMany()
            .HasForeignKey(x => x.SportId)
            .HasConstraintName("fk_teams_sport")
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<CategoryRow>().WithMany()
            .HasForeignKey(x => x.CategoryId)
            .HasConstraintName("fk_teams_category")
            .OnDelete(DeleteBehavior.SetNull);
        builder.HasOne<PlayerRow>().WithMany()
            .HasForeignKey(x => x.CaptainPlayerId)
            .HasConstraintName("fk_teams_captain")
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasIndex(x => new { x.OrganizationId, x.SportId, x.NameNormalized }, "ux_teams_organization_sport_name").IsUnique();
        builder.HasIndex(x => new { x.OrganizationId, x.Status }, "ix_teams_organization_status");
    }
}
