using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AutoOps.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddRentalConditionInspections : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "rental_condition_assessments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    RentalReservationId = table.Column<Guid>(type: "uuid", nullable: false),
                    EvidenceFingerprint = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    ResultJson = table.Column<string>(type: "jsonb", nullable: false),
                    Provider = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    ModelName = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    PromptVersion = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    Status = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    RequestedByUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_rental_condition_assessments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_rental_condition_assessments_AspNetUsers_RequestedByUserId",
                        column: x => x.RequestedByUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_rental_condition_assessments_rental_reservations_RentalRese~",
                        column: x => x.RentalReservationId,
                        principalTable: "rental_reservations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "rental_condition_photos",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    RentalReservationId = table.Column<Guid>(type: "uuid", nullable: false),
                    Stage = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    StorageKey = table.Column<string>(type: "character varying(70)", maxLength: 70, nullable: false),
                    ContentType = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    FileSizeBytes = table.Column<long>(type: "bigint", nullable: false),
                    UploadedByUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    UploadedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_rental_condition_photos", x => x.Id);
                    table.ForeignKey(
                        name: "FK_rental_condition_photos_AspNetUsers_UploadedByUserId",
                        column: x => x.UploadedByUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_rental_condition_photos_rental_reservations_RentalReservati~",
                        column: x => x.RentalReservationId,
                        principalTable: "rental_reservations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "rental_condition_reviews",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    RentalReservationId = table.Column<Guid>(type: "uuid", nullable: false),
                    RentalConditionAssessmentId = table.Column<Guid>(type: "uuid", nullable: false),
                    Decision = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    Notes = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    ReviewedByUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    ReviewedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_rental_condition_reviews", x => x.Id);
                    table.ForeignKey(
                        name: "FK_rental_condition_reviews_AspNetUsers_ReviewedByUserId",
                        column: x => x.ReviewedByUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_rental_condition_reviews_rental_condition_assessments_Renta~",
                        column: x => x.RentalConditionAssessmentId,
                        principalTable: "rental_condition_assessments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_rental_condition_reviews_rental_reservations_RentalReservat~",
                        column: x => x.RentalReservationId,
                        principalTable: "rental_reservations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_rental_condition_assessments_CreatedAtUtc",
                table: "rental_condition_assessments",
                column: "CreatedAtUtc");

            migrationBuilder.CreateIndex(
                name: "IX_rental_condition_assessments_RentalReservationId_EvidenceFi~",
                table: "rental_condition_assessments",
                columns: new[] { "RentalReservationId", "EvidenceFingerprint" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_rental_condition_assessments_RequestedByUserId",
                table: "rental_condition_assessments",
                column: "RequestedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_rental_condition_photos_RentalReservationId_Stage_UploadedA~",
                table: "rental_condition_photos",
                columns: new[] { "RentalReservationId", "Stage", "UploadedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_rental_condition_photos_StorageKey",
                table: "rental_condition_photos",
                column: "StorageKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_rental_condition_photos_UploadedByUserId",
                table: "rental_condition_photos",
                column: "UploadedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_rental_condition_reviews_RentalConditionAssessmentId_Review~",
                table: "rental_condition_reviews",
                columns: new[] { "RentalConditionAssessmentId", "ReviewedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_rental_condition_reviews_RentalReservationId_ReviewedAtUtc",
                table: "rental_condition_reviews",
                columns: new[] { "RentalReservationId", "ReviewedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_rental_condition_reviews_ReviewedByUserId",
                table: "rental_condition_reviews",
                column: "ReviewedByUserId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "rental_condition_photos");

            migrationBuilder.DropTable(
                name: "rental_condition_reviews");

            migrationBuilder.DropTable(
                name: "rental_condition_assessments");
        }
    }
}
