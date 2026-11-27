using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AutoOps.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddRepairPriceVerificationAudit : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "repair_price_verification_records",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    RepairCatalogItemId = table.Column<Guid>(type: "uuid", nullable: false),
                    PerformedByUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    Action = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    EvidenceReference = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    Notes = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    UnitPriceSnapshot = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: false),
                    CurrencyCodeSnapshot = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    PriceSourceSnapshot = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_repair_price_verification_records", x => x.Id);
                    table.ForeignKey(
                        name: "FK_repair_price_verification_records_AspNetUsers_PerformedByUs~",
                        column: x => x.PerformedByUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_repair_price_verification_records_repair_catalog_items_Repa~",
                        column: x => x.RepairCatalogItemId,
                        principalTable: "repair_catalog_items",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_repair_price_verification_records_PerformedByUserId",
                table: "repair_price_verification_records",
                column: "PerformedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_repair_price_verification_records_RepairCatalogItemId_Creat~",
                table: "repair_price_verification_records",
                columns: new[] { "RepairCatalogItemId", "CreatedAtUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "repair_price_verification_records");
        }
    }
}
