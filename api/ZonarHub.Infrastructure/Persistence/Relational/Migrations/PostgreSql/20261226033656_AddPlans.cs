using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ZonarHub.Infrastructure.Persistence.Relational.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class AddPlans : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // The column default (the initial plan's id) assigns the initial plan to every existing organization as the
            // NOT NULL column is added; the plans table and its seed row exist before the foreign key is added below.
            migrationBuilder.AddColumn<Guid>(
                name: "plan_id",
                table: "organizations",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("8c1f3a52-6d0e-4b7a-9f21-3e5d7a9b0c14"));

            migrationBuilder.CreateTable(
                name: "plans",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    key = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    max_tournaments_per_month = table.Column<int>(type: "integer", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("plans_pkey", x => x.id);
                });

            migrationBuilder.InsertData(
                table: "plans",
                columns: new[] { "id", "key", "max_tournaments_per_month", "name" },
                values: new object[] { new Guid("8c1f3a52-6d0e-4b7a-9f21-3e5d7a9b0c14"), "initial", 1, "Inicial" });

            migrationBuilder.CreateIndex(
                name: "idx_organizations_plan_id",
                table: "organizations",
                column: "plan_id");

            migrationBuilder.CreateIndex(
                name: "ux_plans_key",
                table: "plans",
                column: "key",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "fk_organizations_plan",
                table: "organizations",
                column: "plan_id",
                principalTable: "plans",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_organizations_plan",
                table: "organizations");

            migrationBuilder.DropTable(
                name: "plans");

            migrationBuilder.DropIndex(
                name: "idx_organizations_plan_id",
                table: "organizations");

            migrationBuilder.DropColumn(
                name: "plan_id",
                table: "organizations");
        }
    }
}
