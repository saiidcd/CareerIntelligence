using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CareerIntelligence.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddEmploymentType : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "EmploymentType",
                table: "Opportunities",
                type: "TEXT",
                maxLength: 32,
                nullable: false,
                defaultValue: "");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "EmploymentType",
                table: "Opportunities");
        }
    }
}
