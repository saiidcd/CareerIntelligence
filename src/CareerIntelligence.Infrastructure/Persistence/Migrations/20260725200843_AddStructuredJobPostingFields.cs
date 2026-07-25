using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CareerIntelligence.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddStructuredJobPostingFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "CompensationCurrency",
                table: "Opportunities",
                type: "TEXT",
                maxLength: 3,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CompensationText",
                table: "Opportunities",
                type: "TEXT",
                maxLength: 1200,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "MaximumBaseSalary",
                table: "Opportunities",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "MinimumBaseSalary",
                table: "Opportunities",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PreferredQualificationsText",
                table: "Opportunities",
                type: "TEXT",
                maxLength: 12000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RemotePolicyText",
                table: "Opportunities",
                type: "TEXT",
                maxLength: 1200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RequiredQualificationsText",
                table: "Opportunities",
                type: "TEXT",
                maxLength: 12000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ResponsibilitiesText",
                table: "Opportunities",
                type: "TEXT",
                maxLength: 12000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "WorkArrangement",
                table: "Opportunities",
                type: "TEXT",
                maxLength: 32,
                nullable: false,
                defaultValue: "Unknown");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CompensationCurrency",
                table: "Opportunities");

            migrationBuilder.DropColumn(
                name: "CompensationText",
                table: "Opportunities");

            migrationBuilder.DropColumn(
                name: "MaximumBaseSalary",
                table: "Opportunities");

            migrationBuilder.DropColumn(
                name: "MinimumBaseSalary",
                table: "Opportunities");

            migrationBuilder.DropColumn(
                name: "PreferredQualificationsText",
                table: "Opportunities");

            migrationBuilder.DropColumn(
                name: "RemotePolicyText",
                table: "Opportunities");

            migrationBuilder.DropColumn(
                name: "RequiredQualificationsText",
                table: "Opportunities");

            migrationBuilder.DropColumn(
                name: "ResponsibilitiesText",
                table: "Opportunities");

            migrationBuilder.DropColumn(
                name: "WorkArrangement",
                table: "Opportunities");
        }
    }
}
