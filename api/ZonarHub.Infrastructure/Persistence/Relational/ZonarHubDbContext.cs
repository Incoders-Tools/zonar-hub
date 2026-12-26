using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Conventions;
using ZonarHub.Infrastructure.Persistence.Relational.Configurations;
using ZonarHub.Infrastructure.Persistence.Relational.Rows;

namespace ZonarHub.Infrastructure.Persistence.Relational;

/// <summary>
/// The provider-independent relational model of Zonar Hub. Tables, columns, keys and index names mirror the
/// former SQL schema in snake_case; every mapping lives in <c>Configurations/</c>, one class per table.
/// </summary>
public sealed class ZonarHubDbContext(DbContextOptions<ZonarHubDbContext> options) : DbContext(options)
{
    /// <summary><c>organizations</c>.</summary>
    public DbSet<OrganizationRow> Organizations => Set<OrganizationRow>();

    /// <summary><c>plans</c>.</summary>
    public DbSet<PlanRow> Plans => Set<PlanRow>();

    /// <summary><c>sports</c>.</summary>
    public DbSet<SportRow> Sports => Set<SportRow>();

    /// <summary><c>organization_sports</c>.</summary>
    public DbSet<OrganizationSportRow> OrganizationSports => Set<OrganizationSportRow>();

    /// <summary><c>tenant_sports</c>.</summary>
    public DbSet<TenantSportRow> TenantSports => Set<TenantSportRow>();

    /// <summary><c>tenants</c>.</summary>
    public DbSet<TenantRow> Tenants => Set<TenantRow>();

    /// <summary><c>users</c>.</summary>
    public DbSet<UserRow> Users => Set<UserRow>();

    /// <summary><c>email_templates</c>.</summary>
    public DbSet<EmailTemplateRow> EmailTemplates => Set<EmailTemplateRow>();

    /// <summary><c>system_settings</c>.</summary>
    public DbSet<SystemSettingRow> SystemSettings => Set<SystemSettingRow>();

    /// <summary><c>complexes</c>.</summary>
    public DbSet<ComplexRow> Complexes => Set<ComplexRow>();

    /// <summary><c>courts</c>.</summary>
    public DbSet<CourtRow> Courts => Set<CourtRow>();

    /// <summary><c>court_sports</c>.</summary>
    public DbSet<CourtSportRow> CourtSports => Set<CourtSportRow>();

    /// <summary><c>tournaments</c>.</summary>
    public DbSet<TournamentRow> Tournaments => Set<TournamentRow>();

    /// <summary><c>user_organization_assignments</c>.</summary>
    public DbSet<UserOrganizationAssignmentRow> UserOrganizationAssignments => Set<UserOrganizationAssignmentRow>();

    /// <summary><c>tournament_modalities</c>.</summary>
    public DbSet<TournamentModalityRow> TournamentModalities => Set<TournamentModalityRow>();

    /// <summary><c>genders</c>.</summary>
    public DbSet<GenderRow> Genders => Set<GenderRow>();

    /// <summary><c>categories</c>.</summary>
    public DbSet<CategoryRow> Categories => Set<CategoryRow>();

    /// <summary><c>roles</c>.</summary>
    public DbSet<RoleRow> Roles => Set<RoleRow>();

    /// <summary><c>system_modules</c>.</summary>
    public DbSet<SystemModuleRow> SystemModules => Set<SystemModuleRow>();

    /// <summary><c>system_tools</c>.</summary>
    public DbSet<SystemToolRow> SystemTools => Set<SystemToolRow>();

    /// <summary><c>user_organization_permissions</c>.</summary>
    public DbSet<UserOrganizationPermissionRow> UserOrganizationPermissions => Set<UserOrganizationPermissionRow>();

    /// <summary><c>tournament_statuses</c>.</summary>
    public DbSet<TournamentStatusRow> TournamentStatuses => Set<TournamentStatusRow>();

    /// <summary><c>tournament_rules</c>.</summary>
    public DbSet<TournamentRuleRow> TournamentRules => Set<TournamentRuleRow>();

    /// <summary><c>impersonation_sessions</c>.</summary>
    public DbSet<ImpersonationSessionRow> ImpersonationSessions => Set<ImpersonationSessionRow>();

    /// <summary><c>impersonation_audit</c>.</summary>
    public DbSet<ImpersonationAuditRow> ImpersonationAudit => Set<ImpersonationAuditRow>();

    /// <summary><c>tournament_draws</c>.</summary>
    public DbSet<TournamentDrawRow> TournamentDraws => Set<TournamentDrawRow>();

    /// <summary><c>tournament_draw_match_results</c>.</summary>
    public DbSet<TournamentDrawMatchResultRow> TournamentDrawMatchResults => Set<TournamentDrawMatchResultRow>();

    /// <summary><c>tournament_court_slots</c>.</summary>
    public DbSet<TournamentCourtSlotRow> TournamentCourtSlots => Set<TournamentCourtSlotRow>();

    /// <summary><c>tournament_match_schedules</c>.</summary>
    public DbSet<TournamentMatchScheduleRow> TournamentMatchSchedules => Set<TournamentMatchScheduleRow>();

    /// <summary><c>organization_api_keys</c>.</summary>
    public DbSet<OrganizationApiKeyRow> OrganizationApiKeys => Set<OrganizationApiKeyRow>();

    /// <summary><c>integration_idempotency_records</c>.</summary>
    public DbSet<IntegrationIdempotencyRecordRow> IntegrationIdempotencyRecords => Set<IntegrationIdempotencyRecordRow>();

    /// <summary><c>players</c>.</summary>
    public DbSet<PlayerRow> Players => Set<PlayerRow>();

    /// <summary><c>tournament_eligibility_profiles</c>.</summary>
    public DbSet<EligibilityProfileRow> EligibilityProfiles => Set<EligibilityProfileRow>();

    /// <summary><c>tournament_eligibility_profile_slots</c>.</summary>
    public DbSet<EligibilityProfileSlotRow> EligibilityProfileSlots => Set<EligibilityProfileSlotRow>();

    /// <summary><c>teams</c>.</summary>
    public DbSet<TeamRow> Teams => Set<TeamRow>();

    /// <summary><c>team_members</c>.</summary>
    public DbSet<TeamMemberRow> TeamMembers => Set<TeamMemberRow>();

    /// <summary><c>tournament_registrations</c>.</summary>
    public DbSet<TournamentRegistrationRow> TournamentRegistrations => Set<TournamentRegistrationRow>();

    /// <summary><c>tournament_registration_participants</c>.</summary>
    public DbSet<TournamentRegistrationParticipantRow> TournamentRegistrationParticipants =>
        Set<TournamentRegistrationParticipantRow>();

    /// <inheritdoc />
    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // Indexes are declared explicitly with their historical names; no implicit per-foreign-key index.
        configurationBuilder.Conventions.Remove<ForeignKeyIndexConvention>();
    }

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(
            typeof(ZonarHubDbContext).Assembly,
            type => type.Namespace == typeof(SportConfiguration).Namespace);
    }
}
