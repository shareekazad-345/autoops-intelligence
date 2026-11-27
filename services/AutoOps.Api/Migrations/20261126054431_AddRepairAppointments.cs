using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AutoOps.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddRepairAppointments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "repair_appointments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    RepairEstimateId = table.Column<Guid>(type: "uuid", nullable: false),
                    TechnicianId = table.Column<Guid>(type: "uuid", nullable: false),
                    StartsAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    EndsAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    Notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    CreatedByUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CancelledAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CancelledByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    CancellationReason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_repair_appointments", x => x.Id);
                    table.CheckConstraint("CK_repair_appointments_valid_interval", "\"EndsAtUtc\" > \"StartsAtUtc\"");
                    table.ForeignKey(
                        name: "FK_repair_appointments_AspNetUsers_CancelledByUserId",
                        column: x => x.CancelledByUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_repair_appointments_AspNetUsers_CreatedByUserId",
                        column: x => x.CreatedByUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_repair_appointments_repair_estimates_RepairEstimateId",
                        column: x => x.RepairEstimateId,
                        principalTable: "repair_estimates",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_repair_appointments_workshop_technicians_TechnicianId",
                        column: x => x.TechnicianId,
                        principalTable: "workshop_technicians",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_repair_appointments_CancelledByUserId",
                table: "repair_appointments",
                column: "CancelledByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_repair_appointments_CreatedAtUtc",
                table: "repair_appointments",
                column: "CreatedAtUtc");

            migrationBuilder.CreateIndex(
                name: "IX_repair_appointments_CreatedByUserId",
                table: "repair_appointments",
                column: "CreatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_repair_appointments_RepairEstimateId",
                table: "repair_appointments",
                column: "RepairEstimateId",
                unique: true,
                filter: "\"CancelledAtUtc\" IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_repair_appointments_TechnicianId_StartsAtUtc_EndsAtUtc",
                table: "repair_appointments",
                columns: new[] { "TechnicianId", "StartsAtUtc", "EndsAtUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "repair_appointments");
        }
    }
}
