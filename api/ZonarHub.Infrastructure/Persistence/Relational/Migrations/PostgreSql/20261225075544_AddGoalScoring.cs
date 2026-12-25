using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ZonarHub.Infrastructure.Persistence.Relational.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class AddGoalScoring : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Goals and penalties of goal-scored draws; null for set results and for every result stored before.
            migrationBuilder.AddColumn<int>(
                name: "away_goals",
                table: "tournament_draw_match_results",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "away_penalties",
                table: "tournament_draw_match_results",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "home_goals",
                table: "tournament_draw_match_results",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "home_penalties",
                table: "tournament_draw_match_results",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "scoring_kind",
                table: "sports",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "sets");

            // Every existing sport scores in sets (the column default); football and rugby score in goals. By key, so a
            // catalog whose rows have other ids is updated too. Existing draws keep their stored scoring (read as sets).
            migrationBuilder.Sql("UPDATE sports SET scoring_kind = 'goals' WHERE key IN ('futbol', 'rugby');");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "away_goals",
                table: "tournament_draw_match_results");

            migrationBuilder.DropColumn(
                name: "away_penalties",
                table: "tournament_draw_match_results");

            migrationBuilder.DropColumn(
                name: "home_goals",
                table: "tournament_draw_match_results");

            migrationBuilder.DropColumn(
                name: "home_penalties",
                table: "tournament_draw_match_results");

            migrationBuilder.DropColumn(
                name: "scoring_kind",
                table: "sports");
        }
    }
}
