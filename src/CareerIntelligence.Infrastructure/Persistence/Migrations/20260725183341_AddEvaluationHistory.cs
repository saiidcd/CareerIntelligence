using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CareerIntelligence.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddEvaluationHistory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_JobEvaluations_OpportunityId",
                table: "JobEvaluations");

            migrationBuilder.AddColumn<string>(
                name: "EvaluatorVersion",
                table: "JobEvaluations",
                type: "TEXT",
                maxLength: 50,
                nullable: false,
                defaultValue: "deterministic-v1");

            migrationBuilder.AddColumn<string>(
                name: "Trigger",
                table: "JobEvaluations",
                type: "TEXT",
                maxLength: 32,
                nullable: false,
                defaultValue: "InitialSubmission");

            migrationBuilder.CreateIndex(
                name: "IX_JobEvaluations_OpportunityId_EvaluatedAt_Id",
                table: "JobEvaluations",
                columns: new[] { "OpportunityId", "EvaluatedAt", "Id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_JobEvaluations_OpportunityId_EvaluatedAt_Id",
                table: "JobEvaluations");

            migrationBuilder.DropColumn(
                name: "EvaluatorVersion",
                table: "JobEvaluations");

            migrationBuilder.DropColumn(
                name: "Trigger",
                table: "JobEvaluations");

            migrationBuilder.CreateIndex(
                name: "IX_JobEvaluations_OpportunityId",
                table: "JobEvaluations",
                column: "OpportunityId",
                unique: true);
        }
    }
}
