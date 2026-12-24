using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ZonarHub.Infrastructure.Persistence.Relational.Migrations.PostgreSql
{
    /// <summary>
    /// Tournaments gain their category tolerance and players their approval (registration-experience S2, S4). Data changes on
    /// existing rows: every tournament gets a tolerance of 0 (the player's category must be the required one; the former
    /// constant of 1 is gone), and every player is approved (<c>active</c>) without a pending time. The column defaults only
    /// fill the existing rows; the API writes both values on every insert.
    /// </summary>
    public partial class AddCategoryToleranceAndPlayerApproval : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "category_tolerance",
                table: "tournaments",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTime>(
                name: "pending_since_utc",
                table: "players",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "status",
                table: "players",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "active");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "category_tolerance",
                table: "tournaments");

            migrationBuilder.DropColumn(
                name: "pending_since_utc",
                table: "players");

            migrationBuilder.DropColumn(
                name: "status",
                table: "players");
        }
    }
}
