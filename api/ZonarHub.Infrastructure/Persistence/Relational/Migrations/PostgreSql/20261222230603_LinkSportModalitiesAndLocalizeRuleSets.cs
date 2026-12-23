using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ZonarHub.Infrastructure.Persistence.Relational.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class LinkSportModalitiesAndLocalizeRuleSets : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "name_en",
                table: "tournament_rules",
                type: "character varying(160)",
                maxLength: 160,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "name_es",
                table: "tournament_rules",
                type: "character varying(160)",
                maxLength: 160,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "name_pt",
                table: "tournament_rules",
                type: "character varying(160)",
                maxLength: 160,
                nullable: true);

            migrationBuilder.UpdateData(
                table: "sports",
                keyColumn: "id",
                keyValue: new Guid("0f4f3d79-7e34-4df2-ae2f-93986db2b09c"),
                column: "modality_ids",
                value: "[\"550e8400-e29b-41d4-a716-446655440002\",\"550e8400-e29b-41d4-a716-446655440001\"]");

            migrationBuilder.UpdateData(
                table: "sports",
                keyColumn: "id",
                keyValue: new Guid("1c65fdf8-76fc-4a91-a2b5-1d70791bfde1"),
                column: "modality_ids",
                value: "[\"550e8400-e29b-41d4-a716-446655440002\",\"550e8400-e29b-41d4-a716-446655440001\"]");

            migrationBuilder.UpdateData(
                table: "sports",
                keyColumn: "id",
                keyValue: new Guid("293aabec-31db-4f5a-9e22-8eb218f4d11a"),
                column: "modality_ids",
                value: "[\"550e8400-e29b-41d4-a716-446655440003\"]");

            migrationBuilder.UpdateData(
                table: "sports",
                keyColumn: "id",
                keyValue: new Guid("725d42b7-2298-4f55-acf4-4ab99f910fd2"),
                column: "modality_ids",
                value: "[\"550e8400-e29b-41d4-a716-446655440003\"]");

            migrationBuilder.UpdateData(
                table: "sports",
                keyColumn: "id",
                keyValue: new Guid("f57e77a7-24ba-4fd3-a0d3-0b89df6222d2"),
                column: "modality_ids",
                value: "[\"550e8400-e29b-41d4-a716-446655440001\",\"550e8400-e29b-41d4-a716-446655440002\"]");

            migrationBuilder.UpdateData(
                table: "system_tools",
                keyColumn: "id",
                keyValue: "tool_plans",
                column: "is_system_admin_only",
                value: true);

            migrationBuilder.UpdateData(
                table: "system_tools",
                keyColumn: "id",
                keyValue: "tool_tournament_modalities",
                column: "is_system_admin_only",
                value: true);

            migrationBuilder.UpdateData(
                table: "tournament_rules",
                keyColumn: "id",
                keyValue: new Guid("22222222-2222-2222-2222-000000000001"),
                columns: new[] { "name_en", "name_es", "name_pt" },
                values: new object[] { "Best of 3 + super tie-break", "Al mejor de 3 + super tie-break", "Melhor de 3 + super tie-break" });

            migrationBuilder.UpdateData(
                table: "tournament_rules",
                keyColumn: "id",
                keyValue: new Guid("22222222-2222-2222-2222-000000000002"),
                columns: new[] { "name_en", "name_es", "name_pt" },
                values: new object[] { "Pro Set 9 games", "Pro set a 9 juegos", "Pro set de 9 games" });

            migrationBuilder.UpdateData(
                table: "tournament_rules",
                keyColumn: "id",
                keyValue: new Guid("22222222-2222-2222-2222-000000000003"),
                columns: new[] { "name_en", "name_es", "name_pt" },
                values: new object[] { "Round Robin + Knockout", "Fase de grupos + eliminatoria", "Fase de grupos + eliminatória" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "name_en",
                table: "tournament_rules");

            migrationBuilder.DropColumn(
                name: "name_es",
                table: "tournament_rules");

            migrationBuilder.DropColumn(
                name: "name_pt",
                table: "tournament_rules");

            migrationBuilder.UpdateData(
                table: "sports",
                keyColumn: "id",
                keyValue: new Guid("0f4f3d79-7e34-4df2-ae2f-93986db2b09c"),
                column: "modality_ids",
                value: "[]");

            migrationBuilder.UpdateData(
                table: "sports",
                keyColumn: "id",
                keyValue: new Guid("1c65fdf8-76fc-4a91-a2b5-1d70791bfde1"),
                column: "modality_ids",
                value: "[]");

            migrationBuilder.UpdateData(
                table: "sports",
                keyColumn: "id",
                keyValue: new Guid("293aabec-31db-4f5a-9e22-8eb218f4d11a"),
                column: "modality_ids",
                value: "[]");

            migrationBuilder.UpdateData(
                table: "sports",
                keyColumn: "id",
                keyValue: new Guid("725d42b7-2298-4f55-acf4-4ab99f910fd2"),
                column: "modality_ids",
                value: "[]");

            migrationBuilder.UpdateData(
                table: "sports",
                keyColumn: "id",
                keyValue: new Guid("f57e77a7-24ba-4fd3-a0d3-0b89df6222d2"),
                column: "modality_ids",
                value: "[]");

            migrationBuilder.UpdateData(
                table: "system_tools",
                keyColumn: "id",
                keyValue: "tool_plans",
                column: "is_system_admin_only",
                value: false);

            migrationBuilder.UpdateData(
                table: "system_tools",
                keyColumn: "id",
                keyValue: "tool_tournament_modalities",
                column: "is_system_admin_only",
                value: false);
        }
    }
}
