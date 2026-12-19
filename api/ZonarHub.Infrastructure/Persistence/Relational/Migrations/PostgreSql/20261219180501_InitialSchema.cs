using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace ZonarHub.Infrastructure.Persistence.Relational.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class InitialSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "categories",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    short_name = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    key = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    level = table.Column<int>(type: "integer", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
                    created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("categories_pkey", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "email_templates",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    key = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    subject = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    html_body = table.Column<string>(type: "text", nullable: false),
                    description = table.Column<string>(type: "text", nullable: true),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("email_templates_pkey", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "genders",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    key = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
                    created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("genders_pkey", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "impersonation_sessions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    real_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    target_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    started_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    expires_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    revoked_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("impersonation_sessions_pkey", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "organizations",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    display_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    legal_name = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    description = table.Column<string>(type: "text", nullable: true),
                    type = table.Column<string>(type: "text", nullable: false),
                    logo_url = table.Column<string>(type: "text", nullable: true),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    created_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    public_profile_enabled = table.Column<bool>(type: "boolean", nullable: false),
                    website_url = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    instagram_url = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    facebook_url = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    tiktok_url = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    youtube_url = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    whatsapp_phone = table.Column<string>(type: "character varying(17)", maxLength: 17, nullable: true),
                    contact_email = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("organizations_pkey", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "roles",
                columns: table => new
                {
                    id = table.Column<string>(type: "text", nullable: false),
                    name = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    is_system = table.Column<bool>(type: "boolean", nullable: false),
                    created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("roles_pkey", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "sports",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    key = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    icon = table.Column<string>(type: "text", nullable: false),
                    icon_source = table.Column<string>(type: "text", nullable: false),
                    modality_ids = table.Column<string>(type: "text", nullable: false),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("sports_pkey", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "system_modules",
                columns: table => new
                {
                    id = table.Column<string>(type: "text", nullable: false),
                    key = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    label_key = table.Column<string>(type: "character varying(180)", maxLength: 180, nullable: false),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("system_modules_pkey", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "tenants",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    key = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    contact_email = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: false),
                    plan_type = table.Column<string>(type: "text", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("tenants_pkey", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "tournament_modalities",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name_es = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    name_en = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    name_pt = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    key = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("tournament_modalities_pkey", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "tournament_rules",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    description_es = table.Column<string>(type: "text", nullable: true),
                    description_en = table.Column<string>(type: "text", nullable: true),
                    description_pt = table.Column<string>(type: "text", nullable: true),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("tournament_rules_pkey", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "tournament_statuses",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    key = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    name_es = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    name_en = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    name_pt = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    description_es = table.Column<string>(type: "text", nullable: true),
                    description_en = table.Column<string>(type: "text", nullable: true),
                    description_pt = table.Column<string>(type: "text", nullable: true),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("tournament_statuses_pkey", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "impersonation_audit",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    session_id = table.Column<Guid>(type: "uuid", nullable: false),
                    real_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    effective_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    method = table.Column<string>(type: "text", nullable: false),
                    path = table.Column<string>(type: "text", nullable: false),
                    status = table.Column<int>(type: "integer", nullable: true),
                    ip = table.Column<string>(type: "text", nullable: true),
                    user_agent = table.Column<string>(type: "text", nullable: true),
                    occurred_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    event_type = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("impersonation_audit_pkey", x => x.id);
                    table.ForeignKey(
                        name: "impersonation_audit_session_id_fkey",
                        column: x => x.session_id,
                        principalTable: "impersonation_sessions",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "complexes",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    organization_id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    address = table.Column<string>(type: "character varying(400)", maxLength: 400, nullable: false),
                    location = table.Column<string>(type: "text", nullable: true),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    key = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
                    preponderance = table.Column<int>(type: "integer", nullable: false),
                    description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    logo_image_path = table.Column<string>(type: "text", nullable: true),
                    cover_image_path = table.Column<string>(type: "text", nullable: true),
                    layout_diagram_path = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("complexes_pkey", x => x.id);
                    table.ForeignKey(
                        name: "fk_complexes_organization",
                        column: x => x.organization_id,
                        principalTable: "organizations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "tournament_eligibility_profiles",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    organization_id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    name_normalized = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("tournament_eligibility_profiles_pkey", x => x.id);
                    table.ForeignKey(
                        name: "fk_tournament_eligibility_profiles_organization",
                        column: x => x.organization_id,
                        principalTable: "organizations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "organization_sports",
                columns: table => new
                {
                    organization_id = table.Column<Guid>(type: "uuid", nullable: false),
                    sport_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("organization_sports_pkey", x => new { x.organization_id, x.sport_id });
                    table.ForeignKey(
                        name: "fk_organization_sports_org",
                        column: x => x.organization_id,
                        principalTable: "organizations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_organization_sports_sport",
                        column: x => x.sport_id,
                        principalTable: "sports",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "tenant_sports",
                columns: table => new
                {
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    sport_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("tenant_sports_pkey", x => new { x.tenant_id, x.sport_id });
                    table.ForeignKey(
                        name: "fk_tenant_sports_sport",
                        column: x => x.sport_id,
                        principalTable: "sports",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "system_tools",
                columns: table => new
                {
                    id = table.Column<string>(type: "text", nullable: false),
                    key = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    module_id = table.Column<string>(type: "text", nullable: false),
                    label_key = table.Column<string>(type: "character varying(180)", maxLength: 180, nullable: false),
                    route = table.Column<string>(type: "text", nullable: true),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
                    is_system_admin_only = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("system_tools_pkey", x => x.id);
                    table.UniqueConstraint("system_tools_key_key", x => x.key);
                    table.ForeignKey(
                        name: "fk_system_tools_module",
                        column: x => x.module_id,
                        principalTable: "system_modules",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "users",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    email = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: false),
                    full_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    phone = table.Column<string>(type: "text", nullable: true),
                    birth_date = table.Column<DateOnly>(type: "date", nullable: true),
                    password_hash = table.Column<string>(type: "text", nullable: false),
                    role = table.Column<string>(type: "text", nullable: false),
                    role_id = table.Column<string>(type: "text", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    organization_id = table.Column<Guid>(type: "uuid", nullable: true),
                    avatar_url = table.Column<string>(type: "text", nullable: true),
                    locale = table.Column<string>(type: "text", nullable: true),
                    date_format = table.Column<string>(type: "text", nullable: true),
                    is_email_verified = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    verification_code = table.Column<string>(type: "text", nullable: true),
                    verification_code_expires_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    password_reset_token = table.Column<string>(type: "text", nullable: true),
                    password_reset_token_expires_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    refresh_token = table.Column<string>(type: "text", nullable: true),
                    refresh_token_expires_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("users_pkey", x => x.id);
                    table.ForeignKey(
                        name: "fk_users_organization",
                        column: x => x.organization_id,
                        principalTable: "organizations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "fk_users_role",
                        column: x => x.role_id,
                        principalTable: "roles",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_users_tenant",
                        column: x => x.tenant_id,
                        principalTable: "tenants",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "courts",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    complex_id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    surface_type = table.Column<string>(type: "text", nullable: true),
                    is_indoor = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("courts_pkey", x => x.id);
                    table.ForeignKey(
                        name: "fk_courts_complex",
                        column: x => x.complex_id,
                        principalTable: "complexes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "tournament_eligibility_profile_slots",
                columns: table => new
                {
                    profile_id = table.Column<Guid>(type: "uuid", nullable: false),
                    slot_number = table.Column<int>(type: "integer", nullable: false),
                    gender_id = table.Column<Guid>(type: "uuid", nullable: true),
                    category_id = table.Column<Guid>(type: "uuid", nullable: true),
                    min_age = table.Column<int>(type: "integer", nullable: true),
                    max_age = table.Column<int>(type: "integer", nullable: true),
                    label = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
                    required = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_tournament_eligibility_profile_slots", x => new { x.profile_id, x.slot_number });
                    table.ForeignKey(
                        name: "fk_tournament_eligibility_profile_slots_category",
                        column: x => x.category_id,
                        principalTable: "categories",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "fk_tournament_eligibility_profile_slots_gender",
                        column: x => x.gender_id,
                        principalTable: "genders",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "fk_tournament_eligibility_profile_slots_profile",
                        column: x => x.profile_id,
                        principalTable: "tournament_eligibility_profiles",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "tournaments",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    organization_id = table.Column<Guid>(type: "uuid", nullable: false),
                    complex_id = table.Column<Guid>(type: "uuid", nullable: true),
                    sport_id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    start_date = table.Column<DateOnly>(type: "date", nullable: false),
                    end_date = table.Column<DateOnly>(type: "date", nullable: false),
                    status = table.Column<string>(type: "text", nullable: true),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    key = table.Column<string>(type: "text", nullable: true),
                    category_id = table.Column<Guid>(type: "uuid", nullable: true),
                    gender_id = table.Column<Guid>(type: "uuid", nullable: true),
                    modality_id = table.Column<Guid>(type: "uuid", nullable: true),
                    tournament_type_id = table.Column<Guid>(type: "uuid", nullable: true),
                    rule_set_id = table.Column<Guid>(type: "uuid", nullable: true),
                    registration_start_date = table.Column<DateOnly>(type: "date", nullable: true),
                    registration_end_date = table.Column<DateOnly>(type: "date", nullable: true),
                    max_pairs = table.Column<int>(type: "integer", nullable: true),
                    description = table.Column<string>(type: "text", nullable: true),
                    rules = table.Column<string>(type: "text", nullable: true),
                    image_url = table.Column<string>(type: "text", nullable: true),
                    cover_image_url = table.Column<string>(type: "text", nullable: true),
                    registration_fee_per_pair = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: true),
                    prize_money = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: true),
                    points_to_award = table.Column<int>(type: "integer", nullable: true),
                    sum_value = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: true),
                    observations = table.Column<string>(type: "text", nullable: true),
                    selected_court_ids = table.Column<string>(type: "text", nullable: false),
                    is_public = table.Column<bool>(type: "boolean", nullable: false),
                    public_slug = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    eligibility_profile_id = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("tournaments_pkey", x => x.id);
                    table.ForeignKey(
                        name: "fk_tournaments_complex",
                        column: x => x.complex_id,
                        principalTable: "complexes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "fk_tournaments_eligibility_profile",
                        column: x => x.eligibility_profile_id,
                        principalTable: "tournament_eligibility_profiles",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_tournaments_organization",
                        column: x => x.organization_id,
                        principalTable: "organizations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_tournaments_sport",
                        column: x => x.sport_id,
                        principalTable: "sports",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "players",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    organization_id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    first_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    last_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    email = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: true),
                    phone = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    document_id = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    birth_date = table.Column<DateOnly>(type: "date", nullable: true),
                    gender_id = table.Column<Guid>(type: "uuid", nullable: true),
                    category_id = table.Column<Guid>(type: "uuid", nullable: true),
                    club = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("players_pkey", x => x.id);
                    table.ForeignKey(
                        name: "fk_players_category",
                        column: x => x.category_id,
                        principalTable: "categories",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "fk_players_gender",
                        column: x => x.gender_id,
                        principalTable: "genders",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "fk_players_organization",
                        column: x => x.organization_id,
                        principalTable: "organizations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_players_user",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "system_settings",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    key = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    value = table.Column<string>(type: "text", nullable: false),
                    scope = table.Column<string>(type: "text", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    owner_scope_key = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("system_settings_pkey", x => x.id);
                    table.ForeignKey(
                        name: "fk_system_settings_tenant",
                        column: x => x.tenant_id,
                        principalTable: "tenants",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_system_settings_user",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "user_organization_assignments",
                columns: table => new
                {
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    organization_id = table.Column<Guid>(type: "uuid", nullable: false),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
                    created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("user_organization_assignments_pkey", x => new { x.user_id, x.organization_id });
                    table.ForeignKey(
                        name: "fk_user_org_assign_organization",
                        column: x => x.organization_id,
                        principalTable: "organizations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_user_org_assign_user",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "user_organization_permissions",
                columns: table => new
                {
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    organization_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tool_key = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("user_organization_permissions_pkey", x => new { x.user_id, x.organization_id, x.tool_key });
                    table.ForeignKey(
                        name: "fk_user_org_permissions_organization",
                        column: x => x.organization_id,
                        principalTable: "organizations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_user_org_permissions_tool",
                        column: x => x.tool_key,
                        principalTable: "system_tools",
                        principalColumn: "key",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_user_org_permissions_user",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "court_sports",
                columns: table => new
                {
                    court_id = table.Column<Guid>(type: "uuid", nullable: false),
                    sport_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("court_sports_pkey", x => new { x.court_id, x.sport_id });
                    table.ForeignKey(
                        name: "court_sports_court_id_fkey",
                        column: x => x.court_id,
                        principalTable: "courts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "court_sports_sport_id_fkey",
                        column: x => x.sport_id,
                        principalTable: "sports",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "tournament_draws",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tournament_id = table.Column<Guid>(type: "uuid", nullable: false),
                    organization_id = table.Column<Guid>(type: "uuid", nullable: false),
                    status = table.Column<string>(type: "text", nullable: false),
                    format = table.Column<string>(type: "text", nullable: false),
                    participation_format = table.Column<string>(type: "text", nullable: false),
                    randomization_mode = table.Column<string>(type: "text", nullable: false),
                    seed = table.Column<string>(type: "text", nullable: false),
                    options = table.Column<string>(type: "text", nullable: false),
                    request = table.Column<string>(type: "text", nullable: false),
                    structure = table.Column<string>(type: "text", nullable: false),
                    published_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    revision = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("tournament_draws_pkey", x => x.id);
                    table.ForeignKey(
                        name: "fk_tournament_draws_organization",
                        column: x => x.organization_id,
                        principalTable: "organizations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_tournament_draws_tournament",
                        column: x => x.tournament_id,
                        principalTable: "tournaments",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "tournament_registrations",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tournament_id = table.Column<Guid>(type: "uuid", nullable: false),
                    organization_id = table.Column<Guid>(type: "uuid", nullable: false),
                    status = table.Column<string>(type: "text", nullable: false),
                    source = table.Column<string>(type: "text", nullable: false),
                    payment_status = table.Column<string>(type: "text", nullable: false),
                    contact_email = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: true),
                    notes = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    public_name_consent = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    revision = table.Column<int>(type: "integer", nullable: false),
                    created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("tournament_registrations_pkey", x => x.id);
                    table.ForeignKey(
                        name: "fk_tournament_registrations_organization",
                        column: x => x.organization_id,
                        principalTable: "organizations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_tournament_registrations_tournament",
                        column: x => x.tournament_id,
                        principalTable: "tournaments",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "tournament_draw_match_results",
                columns: table => new
                {
                    draw_id = table.Column<Guid>(type: "uuid", nullable: false),
                    match_id = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    status = table.Column<string>(type: "text", nullable: false),
                    sets = table.Column<string>(type: "text", nullable: false),
                    winner_side = table.Column<string>(type: "text", nullable: true),
                    court_id = table.Column<Guid>(type: "uuid", nullable: true),
                    court_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    scheduled_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    started_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    finished_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_tournament_draw_match_results", x => new { x.draw_id, x.match_id });
                    table.ForeignKey(
                        name: "fk_tournament_draw_match_results_court",
                        column: x => x.court_id,
                        principalTable: "courts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "fk_tournament_draw_match_results_draw",
                        column: x => x.draw_id,
                        principalTable: "tournament_draws",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "tournament_registration_participants",
                columns: table => new
                {
                    registration_id = table.Column<Guid>(type: "uuid", nullable: false),
                    slot_number = table.Column<int>(type: "integer", nullable: false),
                    tournament_id = table.Column<Guid>(type: "uuid", nullable: false),
                    active_tournament_id = table.Column<Guid>(type: "uuid", nullable: true),
                    player_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_tournament_registration_participants", x => new { x.registration_id, x.slot_number });
                    table.ForeignKey(
                        name: "fk_tournament_registration_participants_player",
                        column: x => x.player_id,
                        principalTable: "players",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_tournament_registration_participants_registration",
                        column: x => x.registration_id,
                        principalTable: "tournament_registrations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                table: "categories",
                columns: new[] { "id", "created_at_utc", "is_active", "key", "level", "name", "short_name", "sort_order", "updated_at_utc" },
                values: new object[,]
                {
                    { new Guid("b1000000-0000-0000-0000-000000000001"), new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc), true, "first", 1, "1ª Categoría", "1ª", 1, new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("b1000000-0000-0000-0000-000000000002"), new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc), true, "second", 2, "2ª Categoría", "2ª", 2, new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("b1000000-0000-0000-0000-000000000003"), new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc), true, "third", 3, "3ª Categoría", "3ª", 3, new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("b1000000-0000-0000-0000-000000000004"), new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc), true, "fourth", 4, "4ª Categoría", "4ª", 4, new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("b1000000-0000-0000-0000-000000000005"), new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc), true, "fifth", 5, "5ª Categoría", "5ª", 5, new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("b1000000-0000-0000-0000-000000000006"), new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc), true, "sixth", 6, "6ª Categoría", "6ª", 6, new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("b1000000-0000-0000-0000-000000000007"), new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc), true, "seventh", 7, "7ª Categoría", "7ª", 7, new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("b1000000-0000-0000-0000-000000000008"), new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc), false, "promotional", 8, "Promocional", "Promo", 8, new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc) }
                });

            migrationBuilder.InsertData(
                table: "email_templates",
                columns: new[] { "id", "created_at_utc", "description", "html_body", "is_active", "key", "subject", "updated_at_utc" },
                values: new object[,]
                {
                    { new Guid("4a87e5d2-7cd6-4936-b412-37072bd4c3ce"), new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc), "Invitacion de usuario administrada por sistema.", "<h2>Invitacion a ZonarHub</h2><p>Recibiste una invitacion para unirte al sistema.</p><p><a href=\"{{invite_link}}\">Aceptar invitacion</a></p>", true, "auth.invite_user", "Te invitaron a ZonarHub", new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("4f3fd0a3-80ab-4109-ad8a-eeab5762cb41"), new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc), "Codigo de verificacion enviado durante registro.", "<h2>Verificacion de cuenta</h2><p>Tu codigo es:</p><h1 style=\"letter-spacing:4px\">{{code}}</h1><p>Valido por {{expires_minutes}} minutos.</p>", true, "auth.verification_code", "Tu codigo de verificacion - ZonarHub", new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("7be98ec6-af7e-44bb-8d33-55f6ec7db21d"), new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc), "Recuperacion de contrasena para usuarios existentes.", "<h2>Restablecer contrasena</h2><p>Recibimos una solicitud para restablecer tu contrasena.</p><p><a href=\"{{reset_link}}\">Haz clic aqui para restablecer tu contrasena</a></p><p>El enlace es valido por {{expires_hours}} hora(s).</p><p>Si no solicitaste este cambio, puedes ignorar este email.</p>", true, "auth.password_reset", "Restablecer contrasena - ZonarHub", new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("7d95ab14-38f4-446d-b73f-2f7f327d95c2"), new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc), "Plantilla para reautenticacion en acciones sensibles.", "<h2>Reautenticacion requerida</h2><p>Por seguridad, confirma tu identidad con este codigo:</p><h1>{{code}}</h1>", true, "auth.reauthentication", "Verificacion de seguridad", new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("81fd80fe-0dfa-4d3a-b746-d88f02590f1f"), new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc), "Bienvenida luego del registro exitoso.", "<h2>Bienvenido, {{full_name}}!</h2><p>Tu cuenta fue creada exitosamente.</p>", true, "auth.welcome", "Bienvenido a ZonarHub", new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("b3e8fbc8-c244-451f-92f1-b24c519f9484"), new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc), "Plantilla para flujos de magic link.", "<h2>Acceso con enlace magico</h2><p>Usa el siguiente enlace para ingresar:</p><p><a href=\"{{magic_link}}\">Ingresar ahora</a></p>", true, "auth.magic_link", "Acceso rapido a ZonarHub", new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("c2f3d4cf-4902-4532-8170-7728f0437fad"), new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc), "Plantilla para confirmar cambio de correo.", "<h2>Cambio de email</h2><p>Confirmamos que solicitaste cambiar tu correo.</p><p>Codigo: <strong>{{code}}</strong></p>", true, "auth.change_email", "Confirmacion de cambio de email", new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc) }
                });

            migrationBuilder.InsertData(
                table: "genders",
                columns: new[] { "id", "created_at_utc", "is_active", "key", "name", "sort_order", "updated_at_utc" },
                values: new object[,]
                {
                    { new Guid("a1000000-0000-0000-0000-000000000001"), new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc), true, "male", "Caballeros", 1, new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("a1000000-0000-0000-0000-000000000002"), new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc), true, "female", "Damas", 2, new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("a1000000-0000-0000-0000-000000000003"), new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc), true, "mixed", "Mixto", 3, new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc) }
                });

            migrationBuilder.InsertData(
                table: "roles",
                columns: new[] { "id", "created_at_utc", "description", "is_active", "is_system", "name", "updated_at_utc" },
                values: new object[,]
                {
                    { "role001", new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc), "Full platform access and governance permissions", true, true, "system_admin", new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { "role002", new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc), "Tenant administration and operational management permissions", true, true, "admin", new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { "role003", new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc), "Read-only access to administrative data and reports", true, true, "viewer", new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { "role004", new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc), "Operational editing permissions without tenant governance access", true, true, "editor", new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { "role005", new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc), "Standard authenticated user role", true, true, "user", new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { "role006", new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc), "Player-facing role for tournament and registration flows", true, true, "player", new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc) }
                });

            migrationBuilder.InsertData(
                table: "sports",
                columns: new[] { "id", "created_at_utc", "icon", "icon_source", "is_active", "key", "modality_ids", "name", "sort_order", "updated_at_utc" },
                values: new object[,]
                {
                    { new Guid("0f4f3d79-7e34-4df2-ae2f-93986db2b09c"), new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc), "🏓", "unicode", true, "pickleball", "[]", "Pickleball", 5, new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("1c65fdf8-76fc-4a91-a2b5-1d70791bfde1"), new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc), "padel", "svg", true, "padel", "[]", "Padel", 1, new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("293aabec-31db-4f5a-9e22-8eb218f4d11a"), new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc), "⚽", "unicode", true, "futbol", "[]", "Futbol", 3, new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("725d42b7-2298-4f55-acf4-4ab99f910fd2"), new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc), "🏉", "unicode", true, "rugby", "[]", "Rugby", 4, new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("f57e77a7-24ba-4fd3-a0d3-0b89df6222d2"), new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc), "🎾", "unicode", true, "tenis", "[]", "Tenis", 2, new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc) }
                });

            migrationBuilder.InsertData(
                table: "system_modules",
                columns: new[] { "id", "created_at_utc", "is_active", "key", "label_key", "sort_order", "updated_at_utc" },
                values: new object[,]
                {
                    { "module_catalog", new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc), true, "catalog", "admin.permissions.module.catalog", 3, new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { "module_circuit", new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc), true, "circuit", "admin.permissions.module.circuit", 2, new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { "module_dashboard", new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc), true, "dashboard", "admin.permissions.module.dashboard", 1, new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { "module_system", new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc), true, "system", "admin.permissions.module.system", 4, new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc) }
                });

            migrationBuilder.InsertData(
                table: "tournament_modalities",
                columns: new[] { "id", "created_at_utc", "is_active", "key", "name_en", "name_es", "name_pt", "sort_order", "updated_at_utc" },
                values: new object[,]
                {
                    { new Guid("550e8400-e29b-41d4-a716-446655440001"), new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc), true, "single", "Single", "Individual", "Individual", 1, new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("550e8400-e29b-41d4-a716-446655440002"), new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc), true, "doubles", "Doubles", "Parejas", "Duplas", 2, new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("550e8400-e29b-41d4-a716-446655440003"), new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc), true, "teams", "Teams", "Equipos", "Equipes", 3, new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc) }
                });

            migrationBuilder.InsertData(
                table: "tournament_rules",
                columns: new[] { "id", "created_at_utc", "description_en", "description_es", "description_pt", "is_active", "name", "sort_order", "updated_at_utc" },
                values: new object[,]
                {
                    { new Guid("22222222-2222-2222-2222-000000000001"), new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc), "Three sets, super tie-break to 10 points on the deciding set.", "Tres sets, super tie-break a 10 puntos en el último set.", "Três sets, super tie-break até 10 pontos no set decisivo.", true, "Best of 3 + super tie-break", 1, new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("22222222-2222-2222-2222-000000000002"), new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc), "A pro set to 9 games with a tie-break at 8-8.", "Un set largo a 9 juegos con tie-break en 8-8.", "Pro set até 9 games com tie-break em 8-8.", true, "Pro Set 9 games", 2, new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("22222222-2222-2222-2222-000000000003"), new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc), "Group stage followed by single elimination knockout.", "Fase de grupos seguida de eliminatoria directa.", "Fase de grupos seguida de eliminatória direta.", true, "Round Robin + Knockout", 3, new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc) }
                });

            migrationBuilder.InsertData(
                table: "tournament_statuses",
                columns: new[] { "id", "created_at_utc", "description_en", "description_es", "description_pt", "is_active", "key", "name_en", "name_es", "name_pt", "sort_order", "updated_at_utc" },
                values: new object[,]
                {
                    { new Guid("11111111-1111-1111-1111-000000000001"), new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc), "Registration period active", "Período de inscripción activo", "Período de inscrição ativo", true, "registration_open", "Registration open", "Inscripción abierta", "Inscrição aberta", 1, new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("11111111-1111-1111-1111-000000000002"), new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc), "Tournament in progress", "Torneo en progreso", "Torneio em andamento", true, "in_progress", "In progress", "En curso", "Em andamento", 2, new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("11111111-1111-1111-1111-000000000003"), new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc), "Tournament completed", "Torneo completado", "Torneio concluído", true, "finished", "Finished", "Finalizado", "Finalizado", 3, new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("11111111-1111-1111-1111-000000000004"), new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc), "Tournament cancelled", "Torneo cancelado", "Torneio cancelado", true, "cancelled", "Cancelled", "Cancelado", "Cancelado", 4, new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc) }
                });

            migrationBuilder.InsertData(
                table: "system_tools",
                columns: new[] { "id", "created_at_utc", "is_active", "is_system_admin_only", "key", "label_key", "module_id", "route", "sort_order", "updated_at_utc" },
                values: new object[,]
                {
                    { "tool_actions", new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc), true, true, "actions", "admin.nav.actions", "module_system", "/admin/system/actions", 6, new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { "tool_app_logs", new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc), true, true, "app-logs", "admin.appLogs", "module_system", "/admin/system/logs", 8, new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { "tool_audit", new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc), true, true, "audit", "admin.audit", "module_system", "/admin/system/audit", 7, new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { "tool_billing", new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc), true, false, "billing", "admin.billing", "module_system", "/admin/billing", 12, new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { "tool_categories", new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc), true, false, "categories", "admin.categories", "module_catalog", "/admin/catalogs/categories", 2, new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { "tool_complexes", new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc), true, false, "complexes", "admin.complexes", "module_catalog", "/admin/catalogs/complexes", 1, new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { "tool_dashboard", new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc), true, false, "dashboard", "admin.dashboard", "module_dashboard", "/admin", 1, new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { "tool_draw_planner", new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc), true, false, "draw-planner", "admin.drawPlanner", "module_circuit", "/admin/draw-planner", 7, new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { "tool_email_templates", new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc), true, true, "email-templates", "admin.emailTemplates", "module_system", "/admin/system/email-templates", 11, new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { "tool_flyer_backgrounds", new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc), true, false, "flyer-backgrounds", "admin.flyerBackgrounds", "module_catalog", "/admin/flyer-backgrounds", 7, new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { "tool_genders", new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc), true, false, "genders", "admin.genders", "module_catalog", "/admin/catalogs/genders", 3, new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { "tool_organizations", new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc), true, false, "organizations", "admin.organizations", "module_system", "/admin/system/organizations", 4, new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { "tool_plans", new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc), true, false, "plans", "admin.plans", "module_system", "/admin/system/plans", 5, new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { "tool_players", new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc), true, false, "players", "admin.players", "module_circuit", "/admin/players", 5, new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { "tool_registrations", new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc), true, false, "registrations", "admin.registrations", "module_circuit", "/admin/registrations", 4, new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { "tool_roles", new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc), true, true, "roles", "admin.roles", "module_system", "/admin/system/roles", 2, new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { "tool_security", new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc), true, true, "security", "admin.security", "module_system", "/admin/system/security", 9, new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { "tool_settings", new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc), true, false, "settings", "admin.settings", "module_system", "/admin/system/settings", 10, new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { "tool_sports", new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc), true, false, "sports", "admin.sports", "module_catalog", "/admin/catalogs/sports", 4, new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { "tool_teams", new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc), true, false, "teams", "admin.teams", "module_circuit", "/admin/teams", 6, new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { "tool_tournament_eligibility_profiles", new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc), true, false, "tournament-eligibility-profiles", "admin.tournamentEligibilityProfiles", "module_circuit", "/admin/catalogs/tournament-eligibility-profiles", 2, new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { "tool_tournament_modalities", new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc), true, false, "tournament-modalities", "admin.tournamentModalities", "module_catalog", "/admin/catalogs/tournament-modalities", 6, new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { "tool_tournament_rules", new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc), true, false, "tournament-rules", "admin.tournamentRuleSets", "module_circuit", "/admin/catalogs/tournament-rules", 3, new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { "tool_tournament_statuses", new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc), true, false, "tournament-statuses", "admin.tournamentStatuses", "module_catalog", "/admin/catalogs/tournament-statuses", 5, new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { "tool_tournaments", new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc), true, false, "tournaments", "admin.tournaments", "module_circuit", "/admin/tournaments", 1, new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { "tool_users", new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc), true, false, "users", "admin.users", "module_system", "/admin/system/users", 1, new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc) }
                });

            migrationBuilder.CreateIndex(
                name: "categories_key_key",
                table: "categories",
                column: "key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_categories_key",
                table: "categories",
                column: "key");

            migrationBuilder.CreateIndex(
                name: "ix_categories_sort",
                table: "categories",
                column: "sort_order");

            migrationBuilder.CreateIndex(
                name: "ix_complexes_is_active",
                table: "complexes",
                column: "is_active");

            migrationBuilder.CreateIndex(
                name: "ix_complexes_key_org",
                table: "complexes",
                columns: new[] { "organization_id", "key" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_complexes_organization_id",
                table: "complexes",
                column: "organization_id");

            migrationBuilder.CreateIndex(
                name: "court_sports_sport_id_idx",
                table: "court_sports",
                column: "sport_id");

            migrationBuilder.CreateIndex(
                name: "ix_courts_complex_id",
                table: "courts",
                column: "complex_id");

            migrationBuilder.CreateIndex(
                name: "ix_courts_complex_name",
                table: "courts",
                columns: new[] { "complex_id", "name" });

            migrationBuilder.CreateIndex(
                name: "ix_email_templates_is_active",
                table: "email_templates",
                column: "is_active");

            migrationBuilder.CreateIndex(
                name: "ux_email_templates_key",
                table: "email_templates",
                column: "key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "genders_key_key",
                table: "genders",
                column: "key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_genders_key",
                table: "genders",
                column: "key");

            migrationBuilder.CreateIndex(
                name: "ix_genders_sort",
                table: "genders",
                column: "sort_order");

            migrationBuilder.CreateIndex(
                name: "ix_impersonation_audit_effective_user_id",
                table: "impersonation_audit",
                column: "effective_user_id");

            migrationBuilder.CreateIndex(
                name: "ix_impersonation_audit_occurred_at_desc",
                table: "impersonation_audit",
                column: "occurred_at",
                descending: new bool[0]);

            migrationBuilder.CreateIndex(
                name: "ix_impersonation_audit_real_user_id",
                table: "impersonation_audit",
                column: "real_user_id");

            migrationBuilder.CreateIndex(
                name: "ix_impersonation_audit_session_id",
                table: "impersonation_audit",
                column: "session_id");

            migrationBuilder.CreateIndex(
                name: "ix_impersonation_sessions_expires_at",
                table: "impersonation_sessions",
                column: "expires_at",
                descending: new bool[0]);

            migrationBuilder.CreateIndex(
                name: "ix_impersonation_sessions_real_user_id",
                table: "impersonation_sessions",
                column: "real_user_id");

            migrationBuilder.CreateIndex(
                name: "ix_impersonation_sessions_target_user_id",
                table: "impersonation_sessions",
                column: "target_user_id");

            migrationBuilder.CreateIndex(
                name: "idx_organization_sports_org",
                table: "organization_sports",
                column: "organization_id");

            migrationBuilder.CreateIndex(
                name: "idx_organization_sports_sport",
                table: "organization_sports",
                column: "sport_id");

            migrationBuilder.CreateIndex(
                name: "idx_organizations_is_active",
                table: "organizations",
                column: "is_active");

            migrationBuilder.CreateIndex(
                name: "idx_organizations_tenant_active",
                table: "organizations",
                columns: new[] { "tenant_id", "is_active" });

            migrationBuilder.CreateIndex(
                name: "idx_organizations_tenant_id",
                table: "organizations",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "idx_organizations_type",
                table: "organizations",
                column: "type");

            migrationBuilder.CreateIndex(
                name: "ix_players_organization_name",
                table: "players",
                columns: new[] { "organization_id", "last_name", "first_name" });

            migrationBuilder.CreateIndex(
                name: "ix_players_user",
                table: "players",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "ux_players_organization_document",
                table: "players",
                columns: new[] { "organization_id", "document_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_players_organization_email",
                table: "players",
                columns: new[] { "organization_id", "email" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_players_organization_user",
                table: "players",
                columns: new[] { "organization_id", "user_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_roles_is_active",
                table: "roles",
                column: "is_active");

            migrationBuilder.CreateIndex(
                name: "ux_roles_name",
                table: "roles",
                column: "name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "idx_sports_active_sort",
                table: "sports",
                columns: new[] { "is_active", "sort_order" });

            migrationBuilder.CreateIndex(
                name: "idx_sports_key",
                table: "sports",
                column: "key");

            migrationBuilder.CreateIndex(
                name: "sports_key_key",
                table: "sports",
                column: "key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_system_modules_sort_order",
                table: "system_modules",
                column: "sort_order");

            migrationBuilder.CreateIndex(
                name: "system_modules_key_key",
                table: "system_modules",
                column: "key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_system_settings_scope",
                table: "system_settings",
                column: "scope");

            migrationBuilder.CreateIndex(
                name: "ix_system_settings_tenant",
                table: "system_settings",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "ix_system_settings_user",
                table: "system_settings",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "ux_system_settings_scope_key_owner",
                table: "system_settings",
                column: "owner_scope_key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_system_tools_module_id",
                table: "system_tools",
                column: "module_id");

            migrationBuilder.CreateIndex(
                name: "ix_system_tools_sort_order",
                table: "system_tools",
                columns: new[] { "module_id", "sort_order" });

            migrationBuilder.CreateIndex(
                name: "ix_system_tools_system_admin_only",
                table: "system_tools",
                column: "is_system_admin_only");

            migrationBuilder.CreateIndex(
                name: "idx_tenant_sports_sport",
                table: "tenant_sports",
                column: "sport_id");

            migrationBuilder.CreateIndex(
                name: "idx_tenant_sports_tenant",
                table: "tenant_sports",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "ix_tenants_is_active",
                table: "tenants",
                column: "is_active");

            migrationBuilder.CreateIndex(
                name: "ux_tenants_contact_email",
                table: "tenants",
                column: "contact_email",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_tenants_key",
                table: "tenants",
                column: "key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_tournament_draw_match_results_court",
                table: "tournament_draw_match_results",
                column: "court_id");

            migrationBuilder.CreateIndex(
                name: "ix_tournament_draws_organization",
                table: "tournament_draws",
                column: "organization_id");

            migrationBuilder.CreateIndex(
                name: "ux_tournament_draws_tournament",
                table: "tournament_draws",
                column: "tournament_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_tournament_eligibility_profiles_organization_name",
                table: "tournament_eligibility_profiles",
                columns: new[] { "organization_id", "name_normalized" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_tournament_modalities_active_sort",
                table: "tournament_modalities",
                columns: new[] { "is_active", "sort_order" });

            migrationBuilder.CreateIndex(
                name: "ix_tournament_modalities_key",
                table: "tournament_modalities",
                column: "key");

            migrationBuilder.CreateIndex(
                name: "tournament_modalities_key_key",
                table: "tournament_modalities",
                column: "key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_tournament_registration_participants_player",
                table: "tournament_registration_participants",
                column: "player_id");

            migrationBuilder.CreateIndex(
                name: "ux_tournament_registration_participants_active_player",
                table: "tournament_registration_participants",
                columns: new[] { "active_tournament_id", "player_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_tournament_registration_participants_player",
                table: "tournament_registration_participants",
                columns: new[] { "registration_id", "player_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_tournament_registrations_organization",
                table: "tournament_registrations",
                columns: new[] { "organization_id", "is_active" });

            migrationBuilder.CreateIndex(
                name: "ix_tournament_registrations_tournament_status",
                table: "tournament_registrations",
                columns: new[] { "tournament_id", "status" });

            migrationBuilder.CreateIndex(
                name: "ix_tournament_rules_active_sort",
                table: "tournament_rules",
                columns: new[] { "is_active", "sort_order" });

            migrationBuilder.CreateIndex(
                name: "ix_tournament_statuses_active_sort",
                table: "tournament_statuses",
                columns: new[] { "is_active", "sort_order" });

            migrationBuilder.CreateIndex(
                name: "tournament_statuses_key_key",
                table: "tournament_statuses",
                column: "key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_tournaments_category",
                table: "tournaments",
                column: "category_id");

            migrationBuilder.CreateIndex(
                name: "ix_tournaments_complex",
                table: "tournaments",
                column: "complex_id");

            migrationBuilder.CreateIndex(
                name: "ix_tournaments_eligibility_profile",
                table: "tournaments",
                column: "eligibility_profile_id");

            migrationBuilder.CreateIndex(
                name: "ix_tournaments_modality",
                table: "tournaments",
                column: "modality_id");

            migrationBuilder.CreateIndex(
                name: "ix_tournaments_org",
                table: "tournaments",
                column: "organization_id");

            migrationBuilder.CreateIndex(
                name: "ix_tournaments_status",
                table: "tournaments",
                column: "status");

            migrationBuilder.CreateIndex(
                name: "ux_tournaments_org_key",
                table: "tournaments",
                columns: new[] { "organization_id", "key" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_tournaments_public_slug",
                table: "tournaments",
                column: "public_slug",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_user_org_assign_organization_id",
                table: "user_organization_assignments",
                column: "organization_id");

            migrationBuilder.CreateIndex(
                name: "ix_user_org_assign_sort_order",
                table: "user_organization_assignments",
                columns: new[] { "user_id", "sort_order" });

            migrationBuilder.CreateIndex(
                name: "ix_user_org_assign_user_id",
                table: "user_organization_assignments",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "ix_user_org_permissions_organization_id",
                table: "user_organization_permissions",
                column: "organization_id");

            migrationBuilder.CreateIndex(
                name: "ix_user_org_permissions_tool_key",
                table: "user_organization_permissions",
                column: "tool_key");

            migrationBuilder.CreateIndex(
                name: "ix_user_org_permissions_user_id",
                table: "user_organization_permissions",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "ix_users_is_active",
                table: "users",
                column: "is_active");

            migrationBuilder.CreateIndex(
                name: "ix_users_organization_id",
                table: "users",
                column: "organization_id");

            migrationBuilder.CreateIndex(
                name: "ix_users_refresh_token",
                table: "users",
                column: "refresh_token");

            migrationBuilder.CreateIndex(
                name: "ix_users_role_id",
                table: "users",
                column: "role_id");

            migrationBuilder.CreateIndex(
                name: "ix_users_tenant_id",
                table: "users",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "ux_users_email",
                table: "users",
                column: "email",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_users_phone",
                table: "users",
                column: "phone",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "court_sports");

            migrationBuilder.DropTable(
                name: "email_templates");

            migrationBuilder.DropTable(
                name: "impersonation_audit");

            migrationBuilder.DropTable(
                name: "organization_sports");

            migrationBuilder.DropTable(
                name: "system_settings");

            migrationBuilder.DropTable(
                name: "tenant_sports");

            migrationBuilder.DropTable(
                name: "tournament_draw_match_results");

            migrationBuilder.DropTable(
                name: "tournament_eligibility_profile_slots");

            migrationBuilder.DropTable(
                name: "tournament_modalities");

            migrationBuilder.DropTable(
                name: "tournament_registration_participants");

            migrationBuilder.DropTable(
                name: "tournament_rules");

            migrationBuilder.DropTable(
                name: "tournament_statuses");

            migrationBuilder.DropTable(
                name: "user_organization_assignments");

            migrationBuilder.DropTable(
                name: "user_organization_permissions");

            migrationBuilder.DropTable(
                name: "impersonation_sessions");

            migrationBuilder.DropTable(
                name: "courts");

            migrationBuilder.DropTable(
                name: "tournament_draws");

            migrationBuilder.DropTable(
                name: "players");

            migrationBuilder.DropTable(
                name: "tournament_registrations");

            migrationBuilder.DropTable(
                name: "system_tools");

            migrationBuilder.DropTable(
                name: "categories");

            migrationBuilder.DropTable(
                name: "genders");

            migrationBuilder.DropTable(
                name: "users");

            migrationBuilder.DropTable(
                name: "tournaments");

            migrationBuilder.DropTable(
                name: "system_modules");

            migrationBuilder.DropTable(
                name: "roles");

            migrationBuilder.DropTable(
                name: "tenants");

            migrationBuilder.DropTable(
                name: "complexes");

            migrationBuilder.DropTable(
                name: "tournament_eligibility_profiles");

            migrationBuilder.DropTable(
                name: "sports");

            migrationBuilder.DropTable(
                name: "organizations");
        }
    }
}
