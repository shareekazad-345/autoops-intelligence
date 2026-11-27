using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AutoOps.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddRentalFleetAndReservations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "rental_fleet_vehicles",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    RegistrationNumber = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    Make = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Model = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Year = table.Column<int>(type: "integer", nullable: false),
                    Category = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    DailyRate = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: false),
                    CurrencyCode = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    Status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    IsDemo = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_rental_fleet_vehicles", x => x.Id);
                    table.CheckConstraint("CK_rental_fleet_vehicles_positive_rate", "\"DailyRate\" > 0");
                });

            migrationBuilder.CreateTable(
                name: "rental_reservations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    RentalFleetVehicleId = table.Column<Guid>(type: "uuid", nullable: false),
                    LinkedRepairAppointmentId = table.Column<Guid>(type: "uuid", nullable: true),
                    CustomerReference = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    StartsAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    EndsAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    DailyRateSnapshot = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: false),
                    ChargeableDays = table.Column<int>(type: "integer", nullable: false),
                    QuotedBaseAmount = table.Column<decimal>(type: "numeric(16,2)", precision: 16, scale: 2, nullable: false),
                    CurrencyCodeSnapshot = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    CreatedByUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CancelledAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CancelledByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    CancellationReason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_rental_reservations", x => x.Id);
                    table.CheckConstraint("CK_rental_reservations_valid_interval", "\"EndsAtUtc\" > \"StartsAtUtc\"");
                    table.CheckConstraint("CK_rental_reservations_valid_quote", "\"ChargeableDays\" > 0 AND \"DailyRateSnapshot\" > 0 AND \"QuotedBaseAmount\" >= 0");
                    table.ForeignKey(
                        name: "FK_rental_reservations_AspNetUsers_CancelledByUserId",
                        column: x => x.CancelledByUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_rental_reservations_AspNetUsers_CreatedByUserId",
                        column: x => x.CreatedByUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_rental_reservations_rental_fleet_vehicles_RentalFleetVehicl~",
                        column: x => x.RentalFleetVehicleId,
                        principalTable: "rental_fleet_vehicles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_rental_reservations_repair_appointments_LinkedRepairAppoint~",
                        column: x => x.LinkedRepairAppointmentId,
                        principalTable: "repair_appointments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_rental_fleet_vehicles_RegistrationNumber",
                table: "rental_fleet_vehicles",
                column: "RegistrationNumber",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_rental_fleet_vehicles_Status_Category",
                table: "rental_fleet_vehicles",
                columns: new[] { "Status", "Category" });

            migrationBuilder.CreateIndex(
                name: "IX_rental_reservations_CancelledByUserId",
                table: "rental_reservations",
                column: "CancelledByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_rental_reservations_CreatedAtUtc",
                table: "rental_reservations",
                column: "CreatedAtUtc");

            migrationBuilder.CreateIndex(
                name: "IX_rental_reservations_CreatedByUserId",
                table: "rental_reservations",
                column: "CreatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_rental_reservations_LinkedRepairAppointmentId",
                table: "rental_reservations",
                column: "LinkedRepairAppointmentId",
                unique: true,
                filter: "\"LinkedRepairAppointmentId\" IS NOT NULL AND \"CancelledAtUtc\" IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_rental_reservations_RentalFleetVehicleId_StartsAtUtc_EndsAt~",
                table: "rental_reservations",
                columns: new[] { "RentalFleetVehicleId", "StartsAtUtc", "EndsAtUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "rental_reservations");

            migrationBuilder.DropTable(
                name: "rental_fleet_vehicles");
        }
    }
}
