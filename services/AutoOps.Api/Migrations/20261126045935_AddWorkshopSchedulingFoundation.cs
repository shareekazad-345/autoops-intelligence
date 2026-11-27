using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AutoOps.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddWorkshopSchedulingFoundation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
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

            migrationBuilder.CreateTable(
                name: "workshop_technicians",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    FullName = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    Specialty = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_workshop_technicians", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "workshop_time_blocks",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TechnicianId = table.Column<Guid>(type: "uuid", nullable: false),
                    StartsAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    EndsAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    CreatedByUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CancelledAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_workshop_time_blocks", x => x.Id);
                    table.CheckConstraint("CK_workshop_time_blocks_valid_interval", "\"EndsAtUtc\" > \"StartsAtUtc\"");
                    table.ForeignKey(
                        name: "FK_workshop_time_blocks_AspNetUsers_CreatedByUserId",
                        column: x => x.CreatedByUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_workshop_time_blocks_workshop_technicians_TechnicianId",
                        column: x => x.TechnicianId,
                        principalTable: "workshop_technicians",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_repair_price_verification_records_PerformedByUserId1",
                table: "repair_price_verification_records",
                column: "PerformedByUserId1");

            migrationBuilder.CreateIndex(
                name: "IX_repair_price_verification_records_RepairCatalogItemId1",
                table: "repair_price_verification_records",
                column: "RepairCatalogItemId1");

            migrationBuilder.CreateIndex(
                name: "IX_workshop_technicians_IsActive",
                table: "workshop_technicians",
                column: "IsActive");

            migrationBuilder.CreateIndex(
                name: "IX_workshop_time_blocks_CreatedByUserId",
                table: "workshop_time_blocks",
                column: "CreatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_workshop_time_blocks_TechnicianId_StartsAtUtc_EndsAtUtc",
                table: "workshop_time_blocks",
                columns: new[] { "TechnicianId", "StartsAtUtc", "EndsAtUtc" });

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

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_repair_price_verification_records_AspNetUsers_PerformedByU~1",
                table: "repair_price_verification_records");

            migrationBuilder.DropForeignKey(
                name: "FK_repair_price_verification_records_repair_catalog_items_Rep~1",
                table: "repair_price_verification_records");

            migrationBuilder.DropTable(
                name: "workshop_time_blocks");

            migrationBuilder.DropTable(
                name: "workshop_technicians");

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
    }
}
