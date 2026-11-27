using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AutoOps.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddRepairEstimateFoundation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "repair_catalog_items",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Description = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    Kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    UnitOfMeasure = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    UnitPrice = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: false),
                    CurrencyCode = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    PriceSource = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    PriceVerifiedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_repair_catalog_items", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "repair_estimates",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    InspectionReportId = table.Column<Guid>(type: "uuid", nullable: false),
                    SourceHumanReviewId = table.Column<Guid>(type: "uuid", nullable: false),
                    SourceVisionRunId = table.Column<Guid>(type: "uuid", nullable: false),
                    SourceTriageRunId = table.Column<Guid>(type: "uuid", nullable: false),
                    SourceEstimatorRunId = table.Column<Guid>(type: "uuid", nullable: true),
                    CreatedByUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    Status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    CurrencyCode = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    PartsSubtotal = table.Column<decimal>(type: "numeric(16,2)", precision: 16, scale: 2, nullable: false),
                    LaborSubtotal = table.Column<decimal>(type: "numeric(16,2)", precision: 16, scale: 2, nullable: false),
                    TotalAmount = table.Column<decimal>(type: "numeric(16,2)", precision: 16, scale: 2, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_repair_estimates", x => x.Id);
                    table.ForeignKey(
                        name: "FK_repair_estimates_AspNetUsers_CreatedByUserId",
                        column: x => x.CreatedByUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_repair_estimates_ai_agent_runs_SourceEstimatorRunId",
                        column: x => x.SourceEstimatorRunId,
                        principalTable: "ai_agent_runs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_repair_estimates_ai_agent_runs_SourceTriageRunId",
                        column: x => x.SourceTriageRunId,
                        principalTable: "ai_agent_runs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_repair_estimates_ai_agent_runs_SourceVisionRunId",
                        column: x => x.SourceVisionRunId,
                        principalTable: "ai_agent_runs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_repair_estimates_inspection_human_reviews_SourceHumanReview~",
                        column: x => x.SourceHumanReviewId,
                        principalTable: "inspection_human_reviews",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_repair_estimates_inspection_reports_InspectionReportId",
                        column: x => x.InspectionReportId,
                        principalTable: "inspection_reports",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "repair_estimate_lines",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    RepairEstimateId = table.Column<Guid>(type: "uuid", nullable: false),
                    RepairCatalogItemId = table.Column<Guid>(type: "uuid", nullable: false),
                    ItemCode = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    ItemName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    UnitOfMeasure = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Quantity = table.Column<decimal>(type: "numeric(12,3)", precision: 12, scale: 3, nullable: false),
                    UnitPrice = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: false),
                    LineTotal = table.Column<decimal>(type: "numeric(16,2)", precision: 16, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_repair_estimate_lines", x => x.Id);
                    table.ForeignKey(
                        name: "FK_repair_estimate_lines_repair_catalog_items_RepairCatalogIte~",
                        column: x => x.RepairCatalogItemId,
                        principalTable: "repair_catalog_items",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_repair_estimate_lines_repair_estimates_RepairEstimateId",
                        column: x => x.RepairEstimateId,
                        principalTable: "repair_estimates",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_repair_catalog_items_Code",
                table: "repair_catalog_items",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_repair_catalog_items_Kind_IsActive",
                table: "repair_catalog_items",
                columns: new[] { "Kind", "IsActive" });

            migrationBuilder.CreateIndex(
                name: "IX_repair_estimate_lines_RepairCatalogItemId",
                table: "repair_estimate_lines",
                column: "RepairCatalogItemId");

            migrationBuilder.CreateIndex(
                name: "IX_repair_estimate_lines_RepairEstimateId",
                table: "repair_estimate_lines",
                column: "RepairEstimateId");

            migrationBuilder.CreateIndex(
                name: "IX_repair_estimates_CreatedByUserId",
                table: "repair_estimates",
                column: "CreatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_repair_estimates_InspectionReportId_CreatedAtUtc",
                table: "repair_estimates",
                columns: new[] { "InspectionReportId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_repair_estimates_SourceEstimatorRunId",
                table: "repair_estimates",
                column: "SourceEstimatorRunId");

            migrationBuilder.CreateIndex(
                name: "IX_repair_estimates_SourceHumanReviewId",
                table: "repair_estimates",
                column: "SourceHumanReviewId");

            migrationBuilder.CreateIndex(
                name: "IX_repair_estimates_SourceTriageRunId",
                table: "repair_estimates",
                column: "SourceTriageRunId");

            migrationBuilder.CreateIndex(
                name: "IX_repair_estimates_SourceVisionRunId",
                table: "repair_estimates",
                column: "SourceVisionRunId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "repair_estimate_lines");

            migrationBuilder.DropTable(
                name: "repair_catalog_items");

            migrationBuilder.DropTable(
                name: "repair_estimates");
        }
    }
}
