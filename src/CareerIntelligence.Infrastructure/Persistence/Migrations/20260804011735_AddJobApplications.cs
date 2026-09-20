using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CareerIntelligence.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddJobApplications : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "JobApplications",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    OpportunityId = table.Column<Guid>(type: "TEXT", nullable: false),
                    CurrentStage = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    AppliedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: true),
                    LastActivityAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                    NextFollowUpAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: true),
                    WaitingOn = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                    CurrentContactName = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true),
                    CurrentContactEmail = table.Column<string>(type: "TEXT", maxLength: 320, nullable: true),
                    ResumeVersion = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                    CoverLetterVersion = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                    ApplicationUrl = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: true),
                    Notes = table.Column<string>(type: "TEXT", maxLength: 8000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_JobApplications", x => x.Id);
                    table.ForeignKey(
                        name: "FK_JobApplications_Opportunities_OpportunityId",
                        column: x => x.OpportunityId,
                        principalTable: "Opportunities",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ApplicationActivities",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    JobApplicationId = table.Column<Guid>(type: "TEXT", nullable: false),
                    OccurredAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                    Type = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    Summary = table.Column<string>(type: "TEXT", maxLength: 250, nullable: false),
                    Details = table.Column<string>(type: "TEXT", maxLength: 4000, nullable: true),
                    PreviousStage = table.Column<string>(type: "TEXT", maxLength: 64, nullable: true),
                    NewStage = table.Column<string>(type: "TEXT", maxLength: 64, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ApplicationActivities", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ApplicationActivities_JobApplications_JobApplicationId",
                        column: x => x.JobApplicationId,
                        principalTable: "JobApplications",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ApplicationActivities_JobApplicationId_OccurredAt",
                table: "ApplicationActivities",
                columns: new[] { "JobApplicationId", "OccurredAt" });

            migrationBuilder.CreateIndex(
                name: "IX_JobApplications_OpportunityId",
                table: "JobApplications",
                column: "OpportunityId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ApplicationActivities");

            migrationBuilder.DropTable(
                name: "JobApplications");
        }
    }
}
