using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ZonarHub.Infrastructure.Persistence.Relational.Rows;

namespace ZonarHub.Infrastructure.Persistence.Relational.Configurations;

internal sealed class TournamentDrawConfiguration : IEntityTypeConfiguration<TournamentDrawRow>
{
    public void Configure(EntityTypeBuilder<TournamentDrawRow> builder)
    {
        builder.ToTable("tournament_draws").HasDataClass(DataClass.Tenant);
        builder.HasKey(x => x.Id).HasName("tournament_draws_pkey");

        builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(x => x.TournamentId).HasColumnName("tournament_id");
        builder.Property(x => x.OrganizationId).HasColumnName("organization_id");
        builder.Property(x => x.Status).HasColumnName("status");
        builder.Property(x => x.Format).HasColumnName("format");
        builder.Property(x => x.ParticipationFormat).HasColumnName("participation_format");
        builder.Property(x => x.RandomizationMode).HasColumnName("randomization_mode");
        builder.Property(x => x.Seed).HasColumnName("seed");
        builder.Property(x => x.Options).HasColumnName("options").HasJsonTextConversion();
        builder.Property(x => x.Request).HasColumnName("request").HasJsonTextConversion();
        builder.Property(x => x.Structure).HasColumnName("structure").HasJsonTextConversion();
        builder.Property(x => x.PublishedAtUtc).HasColumnName("published_at_utc");
        builder.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
        builder.Property(x => x.UpdatedAtUtc).HasColumnName("updated_at_utc");
        builder.Property(x => x.Revision).HasColumnName("revision").IsConcurrencyToken();

        builder.HasOne<TournamentRow>().WithMany()
            .HasForeignKey(x => x.TournamentId)
            .HasConstraintName("fk_tournament_draws_tournament")
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<OrganizationRow>().WithMany()
            .HasForeignKey(x => x.OrganizationId)
            .HasConstraintName("fk_tournament_draws_organization")
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => x.TournamentId, "ux_tournament_draws_tournament").IsUnique();
        builder.HasIndex(x => x.OrganizationId, "ix_tournament_draws_organization");
    }
}
