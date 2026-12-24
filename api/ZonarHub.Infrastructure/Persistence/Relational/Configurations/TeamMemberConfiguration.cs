using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ZonarHub.Infrastructure.Persistence.Relational.Rows;

namespace ZonarHub.Infrastructure.Persistence.Relational.Configurations;

internal sealed class TeamMemberConfiguration : IEntityTypeConfiguration<TeamMemberRow>
{
    public void Configure(EntityTypeBuilder<TeamMemberRow> builder)
    {
        builder.ToTable("team_members").HasDataClass(DataClass.Tenant);
        builder.HasKey(x => new { x.TeamId, x.PlayerId }).HasName("pk_team_members");

        builder.Property(x => x.TeamId).HasColumnName("team_id");
        builder.Property(x => x.PlayerId).HasColumnName("player_id");
        builder.Property(x => x.Position).HasColumnName("position");

        builder.HasOne<TeamRow>().WithMany()
            .HasForeignKey(x => x.TeamId)
            .HasConstraintName("fk_team_members_team")
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<PlayerRow>().WithMany()
            .HasForeignKey(x => x.PlayerId)
            .HasConstraintName("fk_team_members_player")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => x.PlayerId, "ix_team_members_player");
    }
}
