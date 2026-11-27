using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AutoOps.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddAiAgentFoundation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ai_agent_runs",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    InspectionReportId = table.Column<Guid>(type: "uuid", nullable: false),
                    RequestedByUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    AgentType = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    Status = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    Provider = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    ModelName = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                    PromptVersion = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    ResultJson = table.Column<string>(type: "jsonb", nullable: true),
                    ErrorSummary = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    StartedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CompletedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ai_agent_runs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ai_agent_runs_AspNetUsers_RequestedByUserId",
                        column: x => x.RequestedByUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ai_agent_runs_inspection_reports_InspectionReportId",
                        column: x => x.InspectionReportId,
                        principalTable: "inspection_reports",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ai_agent_run_evidence",
                columns: table => new
                {
                    AiAgentRunId = table.Column<Guid>(type: "uuid", nullable: false),
                    InspectionImageId = table.Column<Guid>(type: "uuid", nullable: false),
                    LinkedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ai_agent_run_evidence", x => new { x.AiAgentRunId, x.InspectionImageId });
                    table.ForeignKey(
                        name: "FK_ai_agent_run_evidence_ai_agent_runs_AiAgentRunId",
                        column: x => x.AiAgentRunId,
                        principalTable: "ai_agent_runs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ai_agent_run_evidence_inspection_images_InspectionImageId",
                        column: x => x.InspectionImageId,
                        principalTable: "inspection_images",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ai_agent_run_evidence_InspectionImageId",
                table: "ai_agent_run_evidence",
                column: "InspectionImageId");

            migrationBuilder.CreateIndex(
                name: "IX_ai_agent_runs_AgentType_Status",
                table: "ai_agent_runs",
                columns: new[] { "AgentType", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_ai_agent_runs_InspectionReportId_CreatedAtUtc",
                table: "ai_agent_runs",
                columns: new[] { "InspectionReportId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_ai_agent_runs_RequestedByUserId",
                table: "ai_agent_runs",
                column: "RequestedByUserId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ai_agent_run_evidence");

            migrationBuilder.DropTable(
                name: "ai_agent_runs");
        }
    }
}
