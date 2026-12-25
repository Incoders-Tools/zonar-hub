using ZonarHub.ApiService.Endpoints.Admin.Onboarding;
using ZonarHub.ApiService.Endpoints.Admin.Dashboard;
using ZonarHub.ApiService.Endpoints.Admin.Catalog.Categories;
using ZonarHub.ApiService.Endpoints.Admin.Catalog.Complexes;
using ZonarHub.ApiService.Endpoints.Admin.Catalog.Courts;
using ZonarHub.ApiService.Endpoints.Admin.Catalog.Genders;
using ZonarHub.ApiService.Endpoints.Admin.Catalog.Sports;
using ZonarHub.ApiService.Endpoints.Admin.Catalog.TournamentModalities;
using ZonarHub.ApiService.Endpoints.Admin.Catalog.TournamentStatuses;
using ZonarHub.ApiService.Endpoints.Admin.Catalog.TournamentRules;
using ZonarHub.ApiService.Endpoints.Admin.System.EmailTemplates;
using ZonarHub.ApiService.Endpoints.Admin.System.Impersonation;
using ZonarHub.ApiService.Endpoints.Admin.System.Organizations;
using ZonarHub.ApiService.Endpoints.Admin.System.Permissions;
using ZonarHub.ApiService.Endpoints.Admin.System.Roles;
using ZonarHub.ApiService.Endpoints.Admin.System.Tenants;
using ZonarHub.ApiService.Endpoints.Admin.System.Users;
using ZonarHub.ApiService.Endpoints.Admin.Circuit.EligibilityProfiles;
using ZonarHub.ApiService.Endpoints.Admin.Circuit.Players;
using ZonarHub.ApiService.Endpoints.Admin.Circuit.Teams;
using ZonarHub.ApiService.Endpoints.Admin.Circuit.Tournaments;
using ZonarHub.ApiService.Configuration;
using ZonarHub.ApiService.Endpoints.Auth;
using ZonarHub.ApiService.Endpoints.Common;
using ZonarHub.ApiService.Endpoints.Integrations;
using ZonarHub.ApiService.Endpoints.Public;
using ZonarHub.ApiService.Security;
using ZonarHub.ApiService.Endpoints.SystemSettings;
using ZonarHub.ApiService.Endpoints.UserPreferences;
using ZonarHub.Application;
using ZonarHub.Infrastructure.DependencyInjection;
using ZonarHub.Infrastructure.Persistence.Relational;

// Development only: load the gitignored repository .env before configuration is built; never overrides set variables.
var dotEnv = DotEnvFile.LoadForDevelopment([Directory.GetCurrentDirectory(), AppContext.BaseDirectory]);

// Deploy step (api/deploy/start.sh): apply pending database migrations and exit without starting the web host.
if (DatabaseMigrationCommand.IsRequested(args))
{
    return await DatabaseMigrationCommand.RunAsync(args);
}

var builder = WebApplication.CreateBuilder(args);

// Add service defaults & Aspire client integrations.
builder.AddServiceDefaults();

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ValidationExceptionHandler>();
builder.Services.AddOpenApi();

var corsOrigins = CorsConfiguration.ResolveAllowedOrigins(builder.Configuration);
builder.Services.AddConfiguredCors(corsOrigins);

// Bearer token (default scheme) for every endpoint, API key scheme only for /api/integrations/v1.
builder.Services.AddApiAuthentication(builder.Configuration);

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddApiSecurity(builder.Configuration);

var app = builder.Build();

if (dotEnv.Path is not null)
{
    app.Logger.LogInformation("Loaded {Count} environment variables from {Path}.", dotEnv.LoadedCount, dotEnv.Path);
}

CorsConfiguration.LogStartupWarnings(app.Logger, corsOrigins);

app.UseExceptionHandler();
app.UseCors();
app.UseApiSecurity();
app.UseAuthentication();
app.UseAuthorization();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.MapGet("/", () => "API service is running.").AllowAnonymous();

app.MapAuthEndpoints();
app.MapSystemSettingsEndpoints();
app.MapUserPreferencesEndpoints();
app.MapOrganizationsEndpoints();
app.MapOrganizationSportsEndpoints();
app.MapTenantSportsEndpoints();
app.MapSportsEndpoints();
app.MapAdminUsersEndpoints();
app.MapAdminPermissionsEndpoints();
app.MapOnboardingEndpoints();
app.MapEmailTemplatesEndpoints();
app.MapCourtsEndpoints();
app.MapComplexesEndpoints();
app.MapTournamentStatusesEndpoints();
app.MapTournamentRulesEndpoints();
app.MapTournamentModalitiesEndpoints();
app.MapAdminTournamentsEndpoints();
app.MapAdminTournamentDrawEndpoints();
app.MapAdminTournamentScheduleEndpoints();
app.MapAdminTournamentRegistrationsEndpoints();
app.MapAdminPlayersEndpoints();
app.MapAdminTeamsEndpoints();
app.MapAdminEligibilityProfilesEndpoints();
app.MapPublicTournamentsEndpoints();
app.MapPublicRegistrationsEndpoints();
app.MapAdminRolesEndpoints();
app.MapAdminDashboardEndpoints();
app.MapCatalogGendersEndpoints();
app.MapCatalogCategoriesEndpoints();
app.MapImpersonationEndpoints();
app.MapOrganizationApiKeysEndpoints();
app.MapIntegrationsV1Endpoints();

app.MapDefaultEndpoints();

app.Run();

return 0;
