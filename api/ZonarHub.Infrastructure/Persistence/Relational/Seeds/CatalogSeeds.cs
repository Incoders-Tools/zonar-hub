using ZonarHub.Infrastructure.Persistence.Relational.Rows;

namespace ZonarHub.Infrastructure.Persistence.Relational.Seeds;

/// <summary>
/// Rows of the fixed catalogs (<see cref="DataClass.System"/>), applied as model seeds (<c>HasData</c>) so every
/// provider's migrations create them. Values are the final state of the former SQL seed and data migrations.
/// </summary>
internal static class CatalogSeeds
{
    /// <summary>
    /// Fixed <c>created_at_utc</c>/<c>updated_at_utc</c> of every seed row; migrations stay deterministic.
    /// </summary>
    internal static readonly DateTime SeededAtUtc = new(2026, 12, 19, 0, 0, 0, DateTimeKind.Utc);

    private const string SingleModalityId = "550e8400-e29b-41d4-a716-446655440001";
    private const string DoublesModalityId = "550e8400-e29b-41d4-a716-446655440002";
    private const string TeamsModalityId = "550e8400-e29b-41d4-a716-446655440003";

    // Each sport lists its modalities with the primary one first; the tournament form preselects it. Football and rugby
    // score their draws in goals, the rest in sets.
    internal static readonly IReadOnlyList<SportRow> Sports =
    [
        Sport("1c65fdf8-76fc-4a91-a2b5-1d70791bfde1", "Padel", "padel", "padel", "svg", 1, [DoublesModalityId, SingleModalityId]),
        Sport("f57e77a7-24ba-4fd3-a0d3-0b89df6222d2", "Tenis", "tenis", "🎾", "unicode", 2, [SingleModalityId, DoublesModalityId]),
        Sport("293aabec-31db-4f5a-9e22-8eb218f4d11a", "Futbol", "futbol", "⚽", "unicode", 3, [TeamsModalityId], "goals"),
        Sport("725d42b7-2298-4f55-acf4-4ab99f910fd2", "Rugby", "rugby", "🏉", "unicode", 4, [TeamsModalityId], "goals"),
        Sport("0f4f3d79-7e34-4df2-ae2f-93986db2b09c", "Pickleball", "pickleball", "🏓", "unicode", 5, [DoublesModalityId, SingleModalityId]),
    ];

    internal static readonly IReadOnlyList<EmailTemplateRow> EmailTemplates =
    [
        EmailTemplate(
            "4f3fd0a3-80ab-4109-ad8a-eeab5762cb41",
            "auth.verification_code",
            "Tu codigo de verificacion - ZonarHub",
            "<h2>Verificacion de cuenta</h2><p>Tu codigo es:</p><h1 style=\"letter-spacing:4px\">{{code}}</h1><p>Valido por {{expires_minutes}} minutos.</p>",
            "Codigo de verificacion enviado durante registro."),
        EmailTemplate(
            "7be98ec6-af7e-44bb-8d33-55f6ec7db21d",
            "auth.password_reset",
            "Restablecer contrasena - ZonarHub",
            "<h2>Restablecer contrasena</h2><p>Recibimos una solicitud para restablecer tu contrasena.</p><p><a href=\"{{reset_link}}\">Haz clic aqui para restablecer tu contrasena</a></p><p>El enlace es valido por {{expires_hours}} hora(s).</p><p>Si no solicitaste este cambio, puedes ignorar este email.</p>",
            "Recuperacion de contrasena para usuarios existentes."),
        EmailTemplate(
            "81fd80fe-0dfa-4d3a-b746-d88f02590f1f",
            "auth.welcome",
            "Bienvenido a ZonarHub",
            "<h2>Bienvenido, {{full_name}}!</h2><p>Tu cuenta fue creada exitosamente.</p>",
            "Bienvenida luego del registro exitoso."),
        EmailTemplate(
            "4a87e5d2-7cd6-4936-b412-37072bd4c3ce",
            "auth.invite_user",
            "Te invitaron a ZonarHub",
            "<h2>Invitacion a ZonarHub</h2><p>Recibiste una invitacion para unirte al sistema.</p><p><a href=\"{{invite_link}}\">Aceptar invitacion</a></p>",
            "Invitacion de usuario administrada por sistema."),
        EmailTemplate(
            "b3e8fbc8-c244-451f-92f1-b24c519f9484",
            "auth.magic_link",
            "Acceso rapido a ZonarHub",
            "<h2>Acceso con enlace magico</h2><p>Usa el siguiente enlace para ingresar:</p><p><a href=\"{{magic_link}}\">Ingresar ahora</a></p>",
            "Plantilla para flujos de magic link."),
        EmailTemplate(
            "c2f3d4cf-4902-4532-8170-7728f0437fad",
            "auth.change_email",
            "Confirmacion de cambio de email",
            "<h2>Cambio de email</h2><p>Confirmamos que solicitaste cambiar tu correo.</p><p>Codigo: <strong>{{code}}</strong></p>",
            "Plantilla para confirmar cambio de correo."),
        EmailTemplate(
            "7d95ab14-38f4-446d-b73f-2f7f327d95c2",
            "auth.reauthentication",
            "Verificacion de seguridad",
            "<h2>Reautenticacion requerida</h2><p>Por seguridad, confirma tu identidad con este codigo:</p><h1>{{code}}</h1>",
            "Plantilla para reautenticacion en acciones sensibles."),
    ];

    internal static readonly IReadOnlyList<TournamentModalityRow> TournamentModalities =
    [
        Modality(SingleModalityId, "Individual", "Single", "Individual", "single", 1),
        Modality(DoublesModalityId, "Parejas", "Doubles", "Duplas", "doubles", 2),
        Modality(TeamsModalityId, "Equipos", "Teams", "Equipes", "teams", 3),
    ];

    internal static readonly IReadOnlyList<GenderRow> Genders =
    [
        Gender("a1000000-0000-0000-0000-000000000001", "Caballeros", "male", 1, players: true, tournaments: true),
        Gender("a1000000-0000-0000-0000-000000000002", "Damas", "female", 2, players: true, tournaments: true),
        Gender("a1000000-0000-0000-0000-000000000003", "Mixto", "mixed", 3, players: false, tournaments: true),
        Gender("a1000000-0000-0000-0000-000000000004", "Sin definir", "unspecified", 4, players: true, tournaments: false),
    ];

    internal static readonly IReadOnlyList<CategoryRow> Categories =
    [
        Category("b1000000-0000-0000-0000-000000000001", "1ª Categoría", "1ª", "first", 1, isActive: true),
        Category("b1000000-0000-0000-0000-000000000002", "2ª Categoría", "2ª", "second", 2, isActive: true),
        Category("b1000000-0000-0000-0000-000000000003", "3ª Categoría", "3ª", "third", 3, isActive: true),
        Category("b1000000-0000-0000-0000-000000000004", "4ª Categoría", "4ª", "fourth", 4, isActive: true),
        Category("b1000000-0000-0000-0000-000000000005", "5ª Categoría", "5ª", "fifth", 5, isActive: true),
        Category("b1000000-0000-0000-0000-000000000006", "6ª Categoría", "6ª", "sixth", 6, isActive: true),
        Category("b1000000-0000-0000-0000-000000000007", "7ª Categoría", "7ª", "seventh", 7, isActive: true),
        Category("b1000000-0000-0000-0000-000000000008", "Promocional", "Promo", "promotional", 8, isActive: false),
    ];

    internal static readonly IReadOnlyList<RoleRow> Roles =
    [
        Role("role001", "system_admin", "Full platform access and governance permissions"),
        Role("role002", "admin", "Tenant administration and operational management permissions"),
        Role("role003", "viewer", "Read-only access to administrative data and reports"),
        Role("role004", "editor", "Operational editing permissions without tenant governance access"),
        Role("role005", "user", "Standard authenticated user role"),
        Role("role006", "player", "Player-facing role for tournament and registration flows"),
    ];

    internal static readonly IReadOnlyList<SystemModuleRow> SystemModules =
    [
        Module("module_dashboard", "dashboard", 1),
        Module("module_circuit", "circuit", 2),
        Module("module_catalog", "catalog", 3),
        Module("module_system", "system", 4),
    ];

    // The former "tenants" tool was removed; "billing" is open to admins. The modalities catalog is global and organization
    // admins see plans in billing, so "tournament-modalities" and "plans" belong to system admins.
    internal static readonly IReadOnlyList<SystemToolRow> SystemTools =
    [
        Tool("tool_dashboard", "dashboard", "module_dashboard", "admin.dashboard", "/admin", 1),

        Tool("tool_tournaments", "tournaments", "module_circuit", "admin.tournaments", "/admin/tournaments", 1),
        Tool("tool_tournament_eligibility_profiles", "tournament-eligibility-profiles", "module_circuit", "admin.tournamentEligibilityProfiles", "/admin/catalogs/tournament-eligibility-profiles", 2),
        Tool("tool_tournament_rules", "tournament-rules", "module_circuit", "admin.tournamentRuleSets", "/admin/catalogs/tournament-rules", 3),
        Tool("tool_registrations", "registrations", "module_circuit", "admin.registrations", "/admin/registrations", 4),
        Tool("tool_players", "players", "module_circuit", "admin.players", "/admin/players", 5),
        Tool("tool_teams", "teams", "module_circuit", "admin.teams", "/admin/teams", 6),
        Tool("tool_draw_planner", "draw-planner", "module_circuit", "admin.drawPlanner", "/admin/draw-planner", 7),

        Tool("tool_complexes", "complexes", "module_catalog", "admin.complexes", "/admin/catalogs/complexes", 1),
        Tool("tool_categories", "categories", "module_catalog", "admin.categories", "/admin/catalogs/categories", 2),
        Tool("tool_genders", "genders", "module_catalog", "admin.genders", "/admin/catalogs/genders", 3),
        Tool("tool_sports", "sports", "module_catalog", "admin.sports", "/admin/catalogs/sports", 4),
        Tool("tool_tournament_statuses", "tournament-statuses", "module_catalog", "admin.tournamentStatuses", "/admin/catalogs/tournament-statuses", 5),
        Tool("tool_tournament_modalities", "tournament-modalities", "module_catalog", "admin.tournamentModalities", "/admin/catalogs/tournament-modalities", 6, systemAdminOnly: true),
        Tool("tool_flyer_backgrounds", "flyer-backgrounds", "module_catalog", "admin.flyerBackgrounds", "/admin/flyer-backgrounds", 7),

        Tool("tool_users", "users", "module_system", "admin.users", "/admin/system/users", 1),
        Tool("tool_roles", "roles", "module_system", "admin.roles", "/admin/system/roles", 2, systemAdminOnly: true),
        Tool("tool_organizations", "organizations", "module_system", "admin.organizations", "/admin/system/organizations", 4),
        Tool("tool_plans", "plans", "module_system", "admin.plans", "/admin/system/plans", 5, systemAdminOnly: true),
        Tool("tool_actions", "actions", "module_system", "admin.nav.actions", "/admin/system/actions", 6, systemAdminOnly: true),
        Tool("tool_audit", "audit", "module_system", "admin.audit", "/admin/system/audit", 7, systemAdminOnly: true),
        Tool("tool_app_logs", "app-logs", "module_system", "admin.appLogs", "/admin/system/logs", 8, systemAdminOnly: true),
        Tool("tool_security", "security", "module_system", "admin.security", "/admin/system/security", 9, systemAdminOnly: true),
        Tool("tool_settings", "settings", "module_system", "admin.settings", "/admin/system/settings", 10),
        Tool("tool_email_templates", "email-templates", "module_system", "admin.emailTemplates", "/admin/system/email-templates", 11, systemAdminOnly: true),
        Tool("tool_billing", "billing", "module_system", "admin.billing", "/admin/billing", 12),
    ];

    /// <summary>The plans catalog: the initial plan (one tournament per calendar month) every organization starts with.</summary>
    internal static readonly IReadOnlyList<PlanRow> Plans =
    [
        new PlanRow
        {
            Id = ZonarHub.Domain.Plans.Plan.Initial.Id.Value,
            Key = ZonarHub.Domain.Plans.Plan.Initial.Key,
            Name = ZonarHub.Domain.Plans.Plan.Initial.Name,
            MaxTournamentsPerMonth = ZonarHub.Domain.Plans.Plan.Initial.MaxTournamentsPerMonth,
        },
    ];

    internal static readonly IReadOnlyList<TournamentStatusRow> TournamentStatuses =
    [
        Status(
            "11111111-1111-1111-1111-000000000001", "registration_open",
            ("Inscripción abierta", "Registration open", "Inscrição aberta"),
            ("Período de inscripción activo", "Registration period active", "Período de inscrição ativo"),
            1),
        Status(
            "11111111-1111-1111-1111-000000000002", "in_progress",
            ("En curso", "In progress", "Em andamento"),
            ("Torneo en progreso", "Tournament in progress", "Torneio em andamento"),
            2),
        Status(
            "11111111-1111-1111-1111-000000000003", "finished",
            ("Finalizado", "Finished", "Finalizado"),
            ("Torneo completado", "Tournament completed", "Torneio concluído"),
            3),
        Status(
            "11111111-1111-1111-1111-000000000004", "cancelled",
            ("Cancelado", "Cancelled", "Cancelado"),
            ("Torneo cancelado", "Tournament cancelled", "Torneio cancelado"),
            4),
    ];

    internal static readonly IReadOnlyList<TournamentRuleRow> TournamentRules =
    [
        Rule(
            "22222222-2222-2222-2222-000000000001", "Best of 3 + super tie-break",
            ("Al mejor de 3 + super tie-break", "Best of 3 + super tie-break", "Melhor de 3 + super tie-break"),
            ("Tres sets, super tie-break a 10 puntos en el último set.",
             "Three sets, super tie-break to 10 points on the deciding set.",
             "Três sets, super tie-break até 10 pontos no set decisivo."),
            1),
        Rule(
            "22222222-2222-2222-2222-000000000002", "Pro Set 9 games",
            ("Pro set a 9 juegos", "Pro Set 9 games", "Pro set de 9 games"),
            ("Un set largo a 9 juegos con tie-break en 8-8.",
             "A pro set to 9 games with a tie-break at 8-8.",
             "Pro set até 9 games com tie-break em 8-8."),
            2),
        Rule(
            "22222222-2222-2222-2222-000000000003", "Round Robin + Knockout",
            ("Fase de grupos + eliminatoria", "Round Robin + Knockout", "Fase de grupos + eliminatória"),
            ("Fase de grupos seguida de eliminatoria directa.",
             "Group stage followed by single elimination knockout.",
             "Fase de grupos seguida de eliminatória direta."),
            3),
    ];

    private static SportRow Sport(
        string id,
        string name,
        string key,
        string icon,
        string iconSource,
        int sortOrder,
        string[] modalityIds,
        string scoringKind = "sets") => new()
    {
        Id = Guid.Parse(id),
        Name = name,
        Key = key,
        Icon = icon,
        IconSource = iconSource,
        ModalityIds = modalityIds.Select(Guid.Parse).ToList(),
        SortOrder = sortOrder,
        ScoringKind = scoringKind,
        IsActive = true,
        CreatedAtUtc = SeededAtUtc,
        UpdatedAtUtc = SeededAtUtc,
    };

    private static EmailTemplateRow EmailTemplate(string id, string key, string subject, string htmlBody, string description) => new()
    {
        Id = Guid.Parse(id),
        Key = key,
        Subject = subject,
        HtmlBody = htmlBody,
        Description = description,
        IsActive = true,
        CreatedAtUtc = SeededAtUtc,
        UpdatedAtUtc = SeededAtUtc,
    };

    private static TournamentModalityRow Modality(string id, string nameEs, string nameEn, string namePt, string key, int sortOrder) => new()
    {
        Id = Guid.Parse(id),
        NameEs = nameEs,
        NameEn = nameEn,
        NamePt = namePt,
        Key = key,
        SortOrder = sortOrder,
        IsActive = true,
        CreatedAtUtc = SeededAtUtc,
        UpdatedAtUtc = SeededAtUtc,
    };

    private static GenderRow Gender(string id, string name, string key, int sortOrder, bool players, bool tournaments) => new()
    {
        Id = Guid.Parse(id),
        Name = name,
        Key = key,
        IsActive = true,
        SortOrder = sortOrder,
        AppliesToPlayers = players,
        AppliesToTournaments = tournaments,
        CreatedAtUtc = SeededAtUtc,
        UpdatedAtUtc = SeededAtUtc,
    };

    private static CategoryRow Category(string id, string name, string shortName, string key, int level, bool isActive) => new()
    {
        Id = Guid.Parse(id),
        Name = name,
        ShortName = shortName,
        Key = key,
        Level = level,
        IsActive = isActive,
        SortOrder = level,
        CreatedAtUtc = SeededAtUtc,
        UpdatedAtUtc = SeededAtUtc,
    };

    private static RoleRow Role(string id, string name, string description) => new()
    {
        Id = id,
        Name = name,
        Description = description,
        IsActive = true,
        IsSystem = true,
        CreatedAtUtc = SeededAtUtc,
        UpdatedAtUtc = SeededAtUtc,
    };

    private static SystemModuleRow Module(string id, string key, int sortOrder) => new()
    {
        Id = id,
        Key = key,
        LabelKey = $"admin.permissions.module.{key}",
        SortOrder = sortOrder,
        IsActive = true,
        CreatedAtUtc = SeededAtUtc,
        UpdatedAtUtc = SeededAtUtc,
    };

    private static SystemToolRow Tool(
        string id,
        string key,
        string moduleId,
        string labelKey,
        string route,
        int sortOrder,
        bool systemAdminOnly = false) => new()
    {
        Id = id,
        Key = key,
        ModuleId = moduleId,
        LabelKey = labelKey,
        Route = route,
        SortOrder = sortOrder,
        IsSystemAdminOnly = systemAdminOnly,
        IsActive = true,
        CreatedAtUtc = SeededAtUtc,
        UpdatedAtUtc = SeededAtUtc,
    };

    private static TournamentStatusRow Status(
        string id,
        string key,
        (string Es, string En, string Pt) names,
        (string Es, string En, string Pt) descriptions,
        int sortOrder) => new()
    {
        Id = Guid.Parse(id),
        Key = key,
        NameEs = names.Es,
        NameEn = names.En,
        NamePt = names.Pt,
        DescriptionEs = descriptions.Es,
        DescriptionEn = descriptions.En,
        DescriptionPt = descriptions.Pt,
        SortOrder = sortOrder,
        IsActive = true,
        CreatedAtUtc = SeededAtUtc,
        UpdatedAtUtc = SeededAtUtc,
    };

    private static TournamentRuleRow Rule(
        string id,
        string name,
        (string Es, string En, string Pt) names,
        (string Es, string En, string Pt) descriptions,
        int sortOrder) => new()
    {
        Id = Guid.Parse(id),
        Name = name,
        NameEs = names.Es,
        NameEn = names.En,
        NamePt = names.Pt,
        DescriptionEs = descriptions.Es,
        DescriptionEn = descriptions.En,
        DescriptionPt = descriptions.Pt,
        SortOrder = sortOrder,
        IsActive = true,
        CreatedAtUtc = SeededAtUtc,
        UpdatedAtUtc = SeededAtUtc,
    };
}
