using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AutoOps.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddHumanReviewFoundation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "inspection_human_reviews",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    InspectionReportId = table.Column<Guid>(type: "uuid", nullable: false),
                    ReviewedByUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    Decision = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    Reason = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    SourceVisionRunId = table.Column<Guid>(type: "uuid", nullable: true),
                    SourceTriageRunId = table.Column<Guid>(type: "uuid", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_inspection_human_reviews", x => x.Id);
                    table.ForeignKey(
                        name: "FK_inspection_human_reviews_AspNetUsers_ReviewedByUserId",
                        column: x => x.ReviewedByUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_inspection_human_reviews_ai_agent_runs_SourceTriageRunId",
                        column: x => x.SourceTriageRunId,
                        principalTable: "ai_agent_runs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_inspection_human_reviews_ai_agent_runs_SourceVisionRunId",
                        column: x => x.SourceVisionRunId,
                        principalTable: "ai_agent_runs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_inspection_human_reviews_inspection_reports_InspectionRepor~",
                        column: x => x.InspectionReportId,
                        principalTable: "inspection_reports",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_inspection_human_reviews_InspectionReportId_CreatedAtUtc",
                table: "inspection_human_reviews",
                columns: new[] { "InspectionReportId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_inspection_human_reviews_ReviewedByUserId",
                table: "inspection_human_reviews",
                column: "ReviewedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_inspection_human_reviews_SourceTriageRunId",
                table: "inspection_human_reviews",
                column: "SourceTriageRunId");

            migrationBuilder.CreateIndex(
                name: "IX_inspection_human_reviews_SourceVisionRunId",
                table: "inspection_human_reviews",
                column: "SourceVisionRunId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "inspection_human_reviews");
        }
    }
}
