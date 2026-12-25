using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ZonarHub.Infrastructure.Persistence.Relational.Rows;

namespace ZonarHub.Infrastructure.Persistence.Relational.Configurations;

internal sealed class TournamentConfiguration : IEntityTypeConfiguration<TournamentRow>
{
    public void Configure(EntityTypeBuilder<TournamentRow> builder)
    {
        builder.ToTable("tournaments").HasDataClass(DataClass.Tenant);
        builder.HasKey(x => x.Id).HasName("tournaments_pkey");

        builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(x => x.OrganizationId).HasColumnName("organization_id");
        builder.Property(x => x.ComplexId).HasColumnName("complex_id");
        builder.Property(x => x.SportId).HasColumnName("sport_id");
        builder.Property(x => x.Name).HasColumnName("name").HasMaxLength(200);
        builder.Property(x => x.StartDate).HasColumnName("start_date");
        builder.Property(x => x.EndDate).HasColumnName("end_date");
        builder.Property(x => x.Status).HasColumnName("status");
        builder.Property(x => x.IsActive).HasColumnName("is_active");
        builder.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
        builder.Property(x => x.UpdatedAtUtc).HasColumnName("updated_at_utc");
        builder.Property(x => x.Key).HasColumnName("key");
        builder.Property(x => x.CategoryId).HasColumnName("category_id");
        builder.Property(x => x.GenderId).HasColumnName("gender_id");
        builder.Property(x => x.ModalityId).HasColumnName("modality_id");
        builder.Property(x => x.TournamentTypeId).HasColumnName("tournament_type_id");
        builder.Property(x => x.RuleSetId).HasColumnName("rule_set_id");
        builder.Property(x => x.RegistrationStartDate).HasColumnName("registration_start_date");
        builder.Property(x => x.RegistrationEndDate).HasColumnName("registration_end_date");
        builder.Property(x => x.MaxPairs).HasColumnName("max_pairs");
        builder.Property(x => x.Description).HasColumnName("description");
        builder.Property(x => x.Rules).HasColumnName("rules");
        builder.Property(x => x.ImageUrl).HasColumnName("image_url");
        builder.Property(x => x.CoverImageUrl).HasColumnName("cover_image_url");
        builder.Property(x => x.RegistrationFeePerPair).HasColumnName("registration_fee_per_pair").HasPrecision(12, 2);
        builder.Property(x => x.PrizeMoney).HasColumnName("prize_money").HasPrecision(12, 2);
        builder.Property(x => x.PointsToAward).HasColumnName("points_to_award");
        builder.Property(x => x.SumValue).HasColumnName("sum_value").HasPrecision(12, 2);
        builder.Property(x => x.Observations).HasColumnName("observations");
        builder.Property(x => x.SelectedCourtIds).HasColumnName("selected_court_ids").HasGuidListJsonConversion();
        builder.Property(x => x.IsPublic).HasColumnName("is_public");
        builder.Property(x => x.PublicSlug).HasColumnName("public_slug").HasMaxLength(80);
        builder.Property(x => x.EligibilityProfileId).HasColumnName("eligibility_profile_id");
        builder.Property(x => x.RegistrationsClosed).HasColumnName("registrations_closed");
        builder.Property(x => x.RegistrationsClosedAtUtc).HasColumnName("registrations_closed_at_utc");
        builder.Property(x => x.CategoryTolerance).HasColumnName("category_tolerance");
        builder.Property(x => x.TeamMinMembers).HasColumnName("team_min_members");
        builder.Property(x => x.TeamMaxMembers).HasColumnName("team_max_members");
        builder.Property(x => x.MatchDurationMinutes).HasColumnName("match_duration_minutes");

        builder.HasOne<OrganizationRow>().WithMany()
            .HasForeignKey(x => x.OrganizationId)
            .HasConstraintName("fk_tournaments_organization")
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<ComplexRow>().WithMany()
            .HasForeignKey(x => x.ComplexId)
            .HasConstraintName("fk_tournaments_complex")
            .OnDelete(DeleteBehavior.SetNull);
        builder.HasOne<SportRow>().WithMany()
            .HasForeignKey(x => x.SportId)
            .HasConstraintName("fk_tournaments_sport")
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<EligibilityProfileRow>().WithMany()
            .HasForeignKey(x => x.EligibilityProfileId)
            .HasConstraintName("fk_tournaments_eligibility_profile")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => x.OrganizationId, "ix_tournaments_org");
        builder.HasIndex(x => x.ComplexId, "ix_tournaments_complex");
        builder.HasIndex(x => x.Status, "ix_tournaments_status");
        builder.HasIndex(x => new { x.OrganizationId, x.Key }, "ux_tournaments_org_key").IsUnique();
        builder.HasIndex(x => x.ModalityId, "ix_tournaments_modality");
        builder.HasIndex(x => x.CategoryId, "ix_tournaments_category");
        builder.HasIndex(x => x.PublicSlug, "ux_tournaments_public_slug").IsUnique();
        builder.HasIndex(x => x.EligibilityProfileId, "ix_tournaments_eligibility_profile");
    }
}
