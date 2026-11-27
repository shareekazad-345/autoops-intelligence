using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AutoOps.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddVerifiedVehicleHandover : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "vehicle_handover_sessions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    RentalReservationId = table.Column<Guid>(type: "uuid", nullable: false),
                    Stage = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Progress = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    StartedByUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    StartedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CaptureTokenHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    CaptureView = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    CaptureExpiresAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CompletedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    CompletedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ConditionNotes = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    OdometerReading = table.Column<int>(type: "integer", nullable: true),
                    FuelLevelPercent = table.Column<int>(type: "integer", nullable: true),
                    RegistrationConfirmed = table.Column<bool>(type: "boolean", nullable: false),
                    CoverageConfirmed = table.Column<bool>(type: "boolean", nullable: false),
                    PhysicalChecksConfirmed = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_vehicle_handover_sessions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_vehicle_handover_sessions_AspNetUsers_CompletedByUserId",
                        column: x => x.CompletedByUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_vehicle_handover_sessions_AspNetUsers_StartedByUserId",
                        column: x => x.StartedByUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_vehicle_handover_sessions_rental_reservations_RentalReserva~",
                        column: x => x.RentalReservationId,
                        principalTable: "rental_reservations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "vehicle_handover_photos",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    VehicleHandoverSessionId = table.Column<Guid>(type: "uuid", nullable: false),
                    View = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    StorageKey = table.Column<string>(type: "character varying(70)", maxLength: 70, nullable: false),
                    ContentType = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    FileSizeBytes = table.Column<long>(type: "bigint", nullable: false),
                    Sha256 = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    CapturedByUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    CapturedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_vehicle_handover_photos", x => x.Id);
                    table.ForeignKey(
                        name: "FK_vehicle_handover_photos_AspNetUsers_CapturedByUserId",
                        column: x => x.CapturedByUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_vehicle_handover_photos_vehicle_handover_sessions_VehicleHa~",
                        column: x => x.VehicleHandoverSessionId,
                        principalTable: "vehicle_handover_sessions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_vehicle_handover_photos_CapturedByUserId",
                table: "vehicle_handover_photos",
                column: "CapturedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_vehicle_handover_photos_Sha256",
                table: "vehicle_handover_photos",
                column: "Sha256",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_vehicle_handover_photos_StorageKey",
                table: "vehicle_handover_photos",
                column: "StorageKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_vehicle_handover_photos_VehicleHandoverSessionId_View",
                table: "vehicle_handover_photos",
                columns: new[] { "VehicleHandoverSessionId", "View" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_vehicle_handover_sessions_CompletedByUserId",
                table: "vehicle_handover_sessions",
                column: "CompletedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_vehicle_handover_sessions_RentalReservationId_Stage",
                table: "vehicle_handover_sessions",
                columns: new[] { "RentalReservationId", "Stage" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_vehicle_handover_sessions_StartedAtUtc",
                table: "vehicle_handover_sessions",
                column: "StartedAtUtc");

            migrationBuilder.CreateIndex(
                name: "IX_vehicle_handover_sessions_StartedByUserId",
                table: "vehicle_handover_sessions",
                column: "StartedByUserId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "vehicle_handover_photos");

            migrationBuilder.DropTable(
                name: "vehicle_handover_sessions");
        }
    }
}
