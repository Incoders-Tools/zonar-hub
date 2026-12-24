using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ZonarHub.Infrastructure.Persistence.Relational.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class AddRegistrationAvailability : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "availability",
                table: "tournament_registrations",
                type: "text",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "availability",
                table: "tournament_registrations");
        }
    }
}
