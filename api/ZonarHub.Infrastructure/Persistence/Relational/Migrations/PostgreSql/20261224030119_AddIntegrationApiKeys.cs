using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ZonarHub.Infrastructure.Persistence.Relational.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class AddIntegrationApiKeys : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "origin_api_key_id",
                table: "tournament_draw_match_results",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "origin_channel",
                table: "tournament_draw_match_results",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "origin_reference",
                table: "tournament_draw_match_results",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "origin_reported_by",
                table: "tournament_draw_match_results",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "origin_user_id",
                table: "tournament_draw_match_results",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "organization_api_keys",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    organization_id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    active_name_normalized = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    prefix = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    secret_hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    scopes = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    created_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    last_used_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    revoked_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_organization_api_keys", x => x.id);
                    table.ForeignKey(
                        name: "fk_organization_api_keys_organization",
                        column: x => x.organization_id,
                        principalTable: "organizations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "integration_idempotency_records",
                columns: table => new
                {
                    api_key_id = table.Column<Guid>(type: "uuid", nullable: false),
                    idempotency_key = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    request_hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    status_code = table.Column<int>(type: "integer", nullable: true),
                    response_json = table.Column<string>(type: "text", nullable: true),
                    created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    expires_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_integration_idempotency_records", x => new { x.api_key_id, x.idempotency_key });
                    table.ForeignKey(
                        name: "fk_integration_idempotency_records_api_key",
                        column: x => x.api_key_id,
                        principalTable: "organization_api_keys",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_integration_idempotency_records_expires_at",
                table: "integration_idempotency_records",
                column: "expires_at_utc");

            migrationBuilder.CreateIndex(
                name: "ux_organization_api_keys_organization_active_name",
                table: "organization_api_keys",
                columns: new[] { "organization_id", "active_name_normalized" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_organization_api_keys_prefix",
                table: "organization_api_keys",
                column: "prefix",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "integration_idempotency_records");

            migrationBuilder.DropTable(
                name: "organization_api_keys");

            migrationBuilder.DropColumn(
                name: "origin_api_key_id",
                table: "tournament_draw_match_results");

            migrationBuilder.DropColumn(
                name: "origin_channel",
                table: "tournament_draw_match_results");

            migrationBuilder.DropColumn(
                name: "origin_reference",
                table: "tournament_draw_match_results");

            migrationBuilder.DropColumn(
                name: "origin_reported_by",
                table: "tournament_draw_match_results");

            migrationBuilder.DropColumn(
                name: "origin_user_id",
                table: "tournament_draw_match_results");
        }
    }
}
