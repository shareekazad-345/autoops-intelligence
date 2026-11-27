using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AutoOps.Api.Migrations
{
    /// <inheritdoc />
    public partial class FixRepairPriceVerificationRelationships : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_repair_price_verification_records_AspNetUsers_PerformedByU~1",
                table: "repair_price_verification_records");

            migrationBuilder.DropForeignKey(
                name: "FK_repair_price_verification_records_repair_catalog_items_Rep~1",
                table: "repair_price_verification_records");

            migrationBuilder.DropIndex(
                name: "IX_repair_price_verification_records_PerformedByUserId1",
                table: "repair_price_verification_records");

            migrationBuilder.DropIndex(
                name: "IX_repair_price_verification_records_RepairCatalogItemId1",
                table: "repair_price_verification_records");

            migrationBuilder.DropColumn(
                name: "PerformedByUserId1",
                table: "repair_price_verification_records");

            migrationBuilder.DropColumn(
                name: "RepairCatalogItemId1",
                table: "repair_price_verification_records");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "PerformedByUserId1",
                table: "repair_price_verification_records",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "RepairCatalogItemId1",
                table: "repair_price_verification_records",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.CreateIndex(
                name: "IX_repair_price_verification_records_PerformedByUserId1",
                table: "repair_price_verification_records",
                column: "PerformedByUserId1");

            migrationBuilder.CreateIndex(
                name: "IX_repair_price_verification_records_RepairCatalogItemId1",
                table: "repair_price_verification_records",
                column: "RepairCatalogItemId1");

            migrationBuilder.AddForeignKey(
                name: "FK_repair_price_verification_records_AspNetUsers_PerformedByU~1",
                table: "repair_price_verification_records",
                column: "PerformedByUserId1",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_repair_price_verification_records_repair_catalog_items_Rep~1",
                table: "repair_price_verification_records",
                column: "RepairCatalogItemId1",
                principalTable: "repair_catalog_items",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
