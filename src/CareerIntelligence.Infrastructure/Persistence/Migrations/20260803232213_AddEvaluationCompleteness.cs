using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CareerIntelligence.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddEvaluationCompleteness : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "CompletenessStatus",
                table: "JobEvaluations",
                type: "TEXT",
                maxLength: 32,
                nullable: false,
                defaultValue: "Unknown");

            migrationBuilder.AddColumn<int>(
                name: "EvidenceCompletenessPercent",
                table: "JobEvaluations",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<bool>(
                name: "IsProvisional",
                table: "JobEvaluations",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "ObservedScore",
                table: "JobEvaluations",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "PotentialScore",
                table: "JobEvaluations",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.Sql(
                """
                UPDATE JobEvaluations
                SET ObservedScore = TotalScore,
                    PotentialScore = TotalScore,
                    EvidenceCompletenessPercent = 0,
                    CompletenessStatus = 'Unknown',
                    IsProvisional = 0
                WHERE ObservedScore = 0
                  AND PotentialScore = 0
                  AND EvidenceCompletenessPercent = 0
                  AND CompletenessStatus = 'Unknown'
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CompletenessStatus",
                table: "JobEvaluations");

            migrationBuilder.DropColumn(
                name: "EvidenceCompletenessPercent",
                table: "JobEvaluations");

            migrationBuilder.DropColumn(
                name: "IsProvisional",
                table: "JobEvaluations");

            migrationBuilder.DropColumn(
                name: "ObservedScore",
                table: "JobEvaluations");

            migrationBuilder.DropColumn(
                name: "PotentialScore",
                table: "JobEvaluations");
        }
    }
}
