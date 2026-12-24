using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ZonarHub.Infrastructure.Persistence.Relational.Migrations.PostgreSql
{
    /// <summary>
    /// Genders gain their scopes (Genders contract) and registrations the gender review flag. Data changes on existing
    /// rows: <c>mixed</c> stops applying to players; the new <c>unspecified</c> gender ("Sin definir") applies only to
    /// players; every player stored with <c>mixed</c> moves to <c>unspecified</c>; a gender an administrator added keeps
    /// both scopes (column default true); existing registrations are not flagged. Down moves the <c>unspecified</c> players
    /// back to <c>mixed</c> before it deletes that gender.
    /// </summary>
    public partial class AddGenderScopesAndRegistrationGenderReview : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "requires_gender_review",
                table: "tournament_registrations",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "applies_to_players",
                table: "genders",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "applies_to_tournaments",
                table: "genders",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.UpdateData(
                table: "genders",
                keyColumn: "id",
                keyValue: new Guid("a1000000-0000-0000-0000-000000000001"),
                columns: new[] { "applies_to_players", "applies_to_tournaments" },
                values: new object[] { true, true });

            migrationBuilder.UpdateData(
                table: "genders",
                keyColumn: "id",
                keyValue: new Guid("a1000000-0000-0000-0000-000000000002"),
                columns: new[] { "applies_to_players", "applies_to_tournaments" },
                values: new object[] { true, true });

            migrationBuilder.UpdateData(
                table: "genders",
                keyColumn: "id",
                keyValue: new Guid("a1000000-0000-0000-0000-000000000003"),
                columns: new[] { "applies_to_players", "applies_to_tournaments" },
                values: new object[] { false, true });

            migrationBuilder.InsertData(
                table: "genders",
                columns: new[] { "id", "applies_to_players", "applies_to_tournaments", "created_at_utc", "is_active", "key", "name", "sort_order", "updated_at_utc" },
                values: new object[] { new Guid("a1000000-0000-0000-0000-000000000004"), true, false, new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc), true, "unspecified", "Sin definir", 4, new DateTime(2026, 12, 19, 0, 0, 0, 0, DateTimeKind.Utc) });

            // Players may no longer be mixed: move them to unspecified (portable SQL).
            migrationBuilder.Sql(
                "UPDATE players SET gender_id = 'a1000000-0000-0000-0000-000000000004' WHERE gender_id = 'a1000000-0000-0000-0000-000000000003';");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                "UPDATE players SET gender_id = 'a1000000-0000-0000-0000-000000000003' WHERE gender_id = 'a1000000-0000-0000-0000-000000000004';");

            migrationBuilder.DeleteData(
                table: "genders",
                keyColumn: "id",
                keyValue: new Guid("a1000000-0000-0000-0000-000000000004"));

            migrationBuilder.DropColumn(
                name: "requires_gender_review",
                table: "tournament_registrations");

            migrationBuilder.DropColumn(
                name: "applies_to_players",
                table: "genders");

            migrationBuilder.DropColumn(
                name: "applies_to_tournaments",
                table: "genders");
        }
    }
}
