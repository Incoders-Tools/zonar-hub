using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ZonarHub.Infrastructure.Persistence.Relational.Rows;

namespace ZonarHub.Infrastructure.Persistence.Relational.Configurations;

internal sealed class EligibilityProfileSlotConfiguration : IEntityTypeConfiguration<EligibilityProfileSlotRow>
{
    public void Configure(EntityTypeBuilder<EligibilityProfileSlotRow> builder)
    {
        builder.ToTable("tournament_eligibility_profile_slots").HasDataClass(DataClass.Tenant);
        builder.HasKey(x => new { x.ProfileId, x.SlotNumber }).HasName("pk_tournament_eligibility_profile_slots");

        builder.Property(x => x.ProfileId).HasColumnName("profile_id");
        builder.Property(x => x.SlotNumber).HasColumnName("slot_number");
        builder.Property(x => x.GenderId).HasColumnName("gender_id");
        builder.Property(x => x.CategoryId).HasColumnName("category_id");
        builder.Property(x => x.MinAge).HasColumnName("min_age");
        builder.Property(x => x.MaxAge).HasColumnName("max_age");
        builder.Property(x => x.Label).HasColumnName("label").HasMaxLength(60);
        builder.Property(x => x.Required).HasColumnName("required");

        builder.HasOne<EligibilityProfileRow>().WithMany()
            .HasForeignKey(x => x.ProfileId)
            .HasConstraintName("fk_tournament_eligibility_profile_slots_profile")
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<GenderRow>().WithMany()
            .HasForeignKey(x => x.GenderId)
            .HasConstraintName("fk_tournament_eligibility_profile_slots_gender")
            .OnDelete(DeleteBehavior.SetNull);
        builder.HasOne<CategoryRow>().WithMany()
            .HasForeignKey(x => x.CategoryId)
            .HasConstraintName("fk_tournament_eligibility_profile_slots_category")
            .OnDelete(DeleteBehavior.SetNull);
    }
}
