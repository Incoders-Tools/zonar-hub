using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ZonarHub.Infrastructure.Persistence.Relational.Rows;

namespace ZonarHub.Infrastructure.Persistence.Relational.Configurations;

internal sealed class TournamentRegistrationConfiguration : IEntityTypeConfiguration<TournamentRegistrationRow>
{
    public void Configure(EntityTypeBuilder<TournamentRegistrationRow> builder)
    {
        builder.ToTable("tournament_registrations").HasDataClass(DataClass.Tenant);
        builder.HasKey(x => x.Id).HasName("tournament_registrations_pkey");

        builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(x => x.TournamentId).HasColumnName("tournament_id");
        builder.Property(x => x.OrganizationId).HasColumnName("organization_id");
        builder.Property(x => x.Status).HasColumnName("status");
        builder.Property(x => x.Source).HasColumnName("source");
        builder.Property(x => x.PaymentStatus).HasColumnName("payment_status");
        builder.Property(x => x.ContactEmail).HasColumnName("contact_email").HasMaxLength(254);
        builder.Property(x => x.Notes).HasColumnName("notes").HasMaxLength(2000);
        builder.Property(x => x.PublicNameConsent).HasColumnName("public_name_consent");
        builder.Property(x => x.SeedRank).HasColumnName("seed_rank");
        builder.Property(x => x.RequiresGenderReview).HasColumnName("requires_gender_review");
        builder.Property(x => x.Availability).HasColumnName("availability").HasJsonDocumentConversion();
        builder.Property(x => x.TeamId).HasColumnName("team_id");
        builder.Property(x => x.IsActive).HasColumnName("is_active");
        builder.Property(x => x.Revision).HasColumnName("revision").IsConcurrencyToken();
        builder.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
        builder.Property(x => x.UpdatedAtUtc).HasColumnName("updated_at_utc");

        builder.HasOne<TournamentRow>().WithMany()
            .HasForeignKey(x => x.TournamentId)
            .HasConstraintName("fk_tournament_registrations_tournament")
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<OrganizationRow>().WithMany()
            .HasForeignKey(x => x.OrganizationId)
            .HasConstraintName("fk_tournament_registrations_organization")
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<TeamRow>().WithMany()
            .HasForeignKey(x => x.TeamId)
            .HasConstraintName("fk_tournament_registrations_team")
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasIndex(x => new { x.TournamentId, x.Status }, "ix_tournament_registrations_tournament_status");
        builder.HasIndex(x => new { x.OrganizationId, x.IsActive }, "ix_tournament_registrations_organization");
        builder.HasIndex(x => x.TeamId, "ix_tournament_registrations_team");
    }
}
