
using AutoOps.Api.Models;

using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace AutoOps.Api.Data;

public class AutoOpsDbContext
    : IdentityDbContext<
        ApplicationUser,
        IdentityRole<Guid>,
        Guid>
{
    public AutoOpsDbContext(
        DbContextOptions<AutoOpsDbContext> options)
        : base(options)
    {
    }

    // ========================================
    // EXISTING DATABASE TABLES
    // ========================================

    public DbSet<Vehicle> Vehicles =>
        Set<Vehicle>();

    public DbSet<InspectionReport> InspectionReports =>
        Set<InspectionReport>();

    public DbSet<InspectionImage> InspectionImages =>
        Set<InspectionImage>();

    public DbSet<AiAgentRun> AiAgentRuns =>
        Set<AiAgentRun>();

    public DbSet<AiAgentRunEvidence> AiAgentRunEvidences =>
        Set<AiAgentRunEvidence>();

    public DbSet<InspectionHumanReview>
        InspectionHumanReviews =>
        Set<InspectionHumanReview>();

    public DbSet<RepairCatalogItem> RepairCatalogItems =>
        Set<RepairCatalogItem>();

    public DbSet<RepairPriceVerificationRecord>
        RepairPriceVerificationRecords =>
        Set<RepairPriceVerificationRecord>();

    public DbSet<RepairEstimate> RepairEstimates =>
        Set<RepairEstimate>();

    public DbSet<RepairEstimateLine> RepairEstimateLines =>
        Set<RepairEstimateLine>();

    public DbSet<WorkshopTechnician>
        WorkshopTechnicians =>
        Set<WorkshopTechnician>();

    public DbSet<WorkshopTimeBlock> WorkshopTimeBlocks =>
        Set<WorkshopTimeBlock>();

    public DbSet<RepairAppointment> RepairAppointments =>
        Set<RepairAppointment>();

    public DbSet<RentalFleetVehicle> RentalFleetVehicles =>
        Set<RentalFleetVehicle>();

    public DbSet<RentalReservation> RentalReservations =>
        Set<RentalReservation>();

    public DbSet<RentalConditionPhoto> RentalConditionPhotos =>
        Set<RentalConditionPhoto>();

    public DbSet<RentalConditionAssessment>
        RentalConditionAssessments =>
        Set<RentalConditionAssessment>();

    public DbSet<RentalConditionReview> RentalConditionReviews =>
        Set<RentalConditionReview>();

    // ========================================
    // NEW — VERIFIED STAFF HANDOVER
    // ========================================

    public DbSet<VehicleHandoverSession>
        VehicleHandoverSessions =>
        Set<VehicleHandoverSession>();

    public DbSet<VehicleHandoverPhoto>
        VehicleHandoverPhotos =>
        Set<VehicleHandoverPhoto>();

    // ========================================
    // ENTITY CONFIGURATION
    // ========================================

    protected override void OnModelCreating(
        ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // ====================================
        // VEHICLES
        // ====================================

        modelBuilder.Entity<Vehicle>(entity =>
        {
            entity.ToTable("vehicles");
            entity.HasKey(x => x.Id);

            entity.Property(x => x.RegistrationNumber)
                .IsRequired().HasMaxLength(30);

            entity.HasIndex(x => x.RegistrationNumber)
                .IsUnique();

            entity.Property(x => x.Make)
                .IsRequired().HasMaxLength(100);

            entity.Property(x => x.Model)
                .IsRequired().HasMaxLength(100);
        });

        // ====================================
        // INSPECTION REPORTS
        // ====================================

        modelBuilder.Entity<InspectionReport>(entity =>
        {
            entity.ToTable("inspection_reports");
            entity.HasKey(x => x.Id);

            entity.Property(x => x.DamageArea)
                .IsRequired().HasMaxLength(100);

            entity.Property(x => x.Description)
                .IsRequired().HasMaxLength(2000);

            entity.Property(x => x.Status)
                .HasConversion<string>()
                .HasMaxLength(30).IsRequired();

            entity.HasOne(x => x.Vehicle)
                .WithMany()
                .HasForeignKey(x => x.VehicleId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(x => x.CreatedByUser)
                .WithMany()
                .HasForeignKey(x => x.CreatedByUserId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(x => x.CreatedAtUtc);
        });

        // ====================================
        // INSPECTION PHOTOGRAPHS
        // ====================================

        modelBuilder.Entity<InspectionImage>(entity =>
        {
            entity.ToTable("inspection_images");
            entity.HasKey(x => x.Id);

            entity.Property(x => x.StorageKey)
                .IsRequired().HasMaxLength(100);

            entity.HasIndex(x => x.StorageKey).IsUnique();

            entity.Property(x => x.ContentType)
                .IsRequired().HasMaxLength(50);

            entity.Property(x => x.FileSizeBytes)
                .IsRequired();

            entity.HasOne(x => x.InspectionReport)
                .WithMany()
                .HasForeignKey(x => x.InspectionReportId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(x => x.UploadedByUser)
                .WithMany()
                .HasForeignKey(x => x.UploadedByUserId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(x => x.InspectionReportId);
            entity.HasIndex(x => x.UploadedAtUtc);
        });

        // ====================================
        // AI AGENT RUNS
        // ====================================

        modelBuilder.Entity<AiAgentRun>(entity =>
        {
            entity.ToTable("ai_agent_runs");
            entity.HasKey(x => x.Id);

            entity.Property(x => x.AgentType)
                .HasConversion<string>()
                .HasMaxLength(50).IsRequired();

            entity.Property(x => x.Status)
                .HasConversion<string>()
                .HasMaxLength(40).IsRequired();

            entity.Property(x => x.Provider)
                .HasMaxLength(100);

            entity.Property(x => x.ModelName)
                .HasMaxLength(150);

            entity.Property(x => x.PromptVersion)
                .IsRequired().HasMaxLength(50);

            entity.Property(x => x.ResultJson)
                .HasColumnType("jsonb");

            entity.Property(x => x.ErrorSummary)
                .HasMaxLength(2000);

            entity.HasOne(x => x.InspectionReport)
                .WithMany()
                .HasForeignKey(x => x.InspectionReportId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(x => x.RequestedByUser)
                .WithMany()
                .HasForeignKey(x => x.RequestedByUserId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(x => new
            {
                x.InspectionReportId,
                x.CreatedAtUtc
            });

            entity.HasIndex(x => new
            {
                x.AgentType,
                x.Status
            });
        });

        // ====================================
        // AI AGENT EVIDENCE
        // ====================================

        modelBuilder.Entity<AiAgentRunEvidence>(entity =>
        {
            entity.ToTable("ai_agent_run_evidence");

            entity.HasKey(x => new
            {
                x.AiAgentRunId,
                x.InspectionImageId
            });

            entity.HasOne(x => x.AiAgentRun)
                .WithMany(x => x.EvidenceImages)
                .HasForeignKey(x => x.AiAgentRunId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(x => x.InspectionImage)
                .WithMany()
                .HasForeignKey(x => x.InspectionImageId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(x => x.InspectionImageId);
        });

        // ====================================
        // HUMAN INSPECTION REVIEWS
        // ====================================

        modelBuilder.Entity<InspectionHumanReview>(entity =>
        {
            entity.ToTable("inspection_human_reviews");
            entity.HasKey(x => x.Id);

            entity.HasOne(x => x.InspectionReport)
                .WithMany()
                .HasForeignKey(x => x.InspectionReportId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(x => x.ReviewedByUserId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.Property(x => x.Decision)
                .HasConversion<string>()
                .HasMaxLength(40).IsRequired();

            entity.Property(x => x.Reason)
                .IsRequired().HasMaxLength(2000);

            entity.Property(x => x.CreatedAtUtc)
                .IsRequired();

            entity.HasOne<AiAgentRun>()
                .WithMany()
                .HasForeignKey(x => x.SourceVisionRunId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne<AiAgentRun>()
                .WithMany()
                .HasForeignKey(x => x.SourceTriageRunId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(x => new
            {
                x.InspectionReportId,
                x.CreatedAtUtc
            });
        });

        // ====================================
        // REPAIR CATALOG
        // ====================================

        modelBuilder.Entity<RepairCatalogItem>(entity =>
        {
            entity.ToTable("repair_catalog_items");
            entity.HasKey(x => x.Id);

            entity.Property(x => x.Code)
                .IsRequired().HasMaxLength(50);

            entity.HasIndex(x => x.Code).IsUnique();

            entity.Property(x => x.Name)
                .IsRequired().HasMaxLength(200);

            entity.Property(x => x.Description)
                .HasMaxLength(1000);

            entity.Property(x => x.Kind)
                .HasConversion<string>()
                .HasMaxLength(20).IsRequired();

            entity.Property(x => x.UnitOfMeasure)
                .IsRequired().HasMaxLength(20);

            entity.Property(x => x.UnitPrice)
                .HasPrecision(14, 2).IsRequired();

            entity.Property(x => x.CurrencyCode)
                .IsRequired().HasMaxLength(3);

            entity.Property(x => x.PriceSource)
                .HasMaxLength(300);

            entity.Property(x => x.IsActive).IsRequired();
            entity.Property(x => x.CreatedAtUtc).IsRequired();
            entity.Property(x => x.UpdatedAtUtc).IsRequired();

            entity.HasIndex(x => new
            {
                x.Kind,
                x.IsActive
            });
        });

        // ====================================
        // REPAIR PRICE VERIFICATION AUDIT
        // ====================================

        // Corrected navigation relationships.
        // These must not create shadow Id1 keys.

        modelBuilder.Entity<RepairPriceVerificationRecord>(
            entity =>
            {
                entity.ToTable(
                    "repair_price_verification_records");

                entity.HasKey(x => x.Id);

                entity.Property(x => x.Action)
                    .HasConversion<string>()
                    .HasMaxLength(30).IsRequired();

                entity.Property(x => x.EvidenceReference)
                    .IsRequired().HasMaxLength(300);

                entity.Property(x => x.Notes)
                    .IsRequired().HasMaxLength(1000);

                entity.Property(x => x.UnitPriceSnapshot)
                    .HasPrecision(14, 2).IsRequired();

                entity.Property(x => x.CurrencyCodeSnapshot)
                    .IsRequired().HasMaxLength(3);

                entity.Property(x => x.PriceSourceSnapshot)
                    .HasMaxLength(300);

                entity.Property(x => x.CreatedAtUtc)
                    .IsRequired();

                entity.HasOne(x => x.RepairCatalogItem)
                    .WithMany()
                    .HasForeignKey(x => x.RepairCatalogItemId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(x => x.PerformedByUser)
                    .WithMany()
                    .HasForeignKey(x => x.PerformedByUserId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(x => new
                {
                    x.RepairCatalogItemId,
                    x.CreatedAtUtc
                });
            });

        // ====================================
        // FORMAL REPAIR ESTIMATES
        // ====================================

        modelBuilder.Entity<RepairEstimate>(entity =>
        {
            entity.ToTable("repair_estimates");
            entity.HasKey(x => x.Id);

            entity.HasOne(x => x.InspectionReport)
                .WithMany()
                .HasForeignKey(x => x.InspectionReportId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(x => x.SourceHumanReview)
                .WithMany()
                .HasForeignKey(x => x.SourceHumanReviewId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(x => x.CreatedByUser)
                .WithMany()
                .HasForeignKey(x => x.CreatedByUserId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne<AiAgentRun>()
                .WithMany()
                .HasForeignKey(x => x.SourceVisionRunId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne<AiAgentRun>()
                .WithMany()
                .HasForeignKey(x => x.SourceTriageRunId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne<AiAgentRun>()
                .WithMany()
                .HasForeignKey(x => x.SourceEstimatorRunId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.Property(x => x.Status)
                .HasConversion<string>()
                .HasMaxLength(30).IsRequired();

            entity.Property(x => x.CurrencyCode)
                .IsRequired().HasMaxLength(3);

            entity.Property(x => x.PartsSubtotal)
                .HasPrecision(16, 2).IsRequired();

            entity.Property(x => x.LaborSubtotal)
                .HasPrecision(16, 2).IsRequired();

            entity.Property(x => x.TotalAmount)
                .HasPrecision(16, 2).IsRequired();

            entity.Property(x => x.CreatedAtUtc).IsRequired();
            entity.Property(x => x.UpdatedAtUtc).IsRequired();

            entity.HasIndex(x => new
            {
                x.InspectionReportId,
                x.CreatedAtUtc
            });
        });

        // ====================================
        // REPAIR ESTIMATE LINES
        // ====================================

        modelBuilder.Entity<RepairEstimateLine>(entity =>
        {
            entity.ToTable("repair_estimate_lines");
            entity.HasKey(x => x.Id);

            entity.HasOne(x => x.RepairEstimate)
                .WithMany(x => x.Lines)
                .HasForeignKey(x => x.RepairEstimateId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(x => x.RepairCatalogItem)
                .WithMany()
                .HasForeignKey(x => x.RepairCatalogItemId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.Property(x => x.ItemCode)
                .IsRequired().HasMaxLength(50);

            entity.Property(x => x.ItemName)
                .IsRequired().HasMaxLength(200);

            entity.Property(x => x.Kind)
                .HasConversion<string>()
                .HasMaxLength(20).IsRequired();

            entity.Property(x => x.UnitOfMeasure)
                .IsRequired().HasMaxLength(20);

            entity.Property(x => x.Quantity)
                .HasPrecision(12, 3).IsRequired();

            entity.Property(x => x.UnitPrice)
                .HasPrecision(14, 2).IsRequired();

            entity.Property(x => x.LineTotal)
                .HasPrecision(16, 2).IsRequired();

            entity.HasIndex(x => x.RepairCatalogItemId);
        });

        // ====================================
        // WORKSHOP TECHNICIANS
        // ====================================

        modelBuilder.Entity<WorkshopTechnician>(entity =>
        {
            entity.ToTable("workshop_technicians");
            entity.HasKey(x => x.Id);

            entity.Property(x => x.FullName)
                .IsRequired().HasMaxLength(150);

            entity.Property(x => x.Specialty)
                .IsRequired().HasMaxLength(100);

            entity.Property(x => x.IsActive).IsRequired();
            entity.Property(x => x.CreatedAtUtc).IsRequired();

            entity.HasIndex(x => x.IsActive);
        });

        // ====================================
        // WORKSHOP TIME BLOCKS
        // ====================================

        modelBuilder.Entity<WorkshopTimeBlock>(entity =>
        {
            entity.ToTable("workshop_time_blocks", table =>
            {
                table.HasCheckConstraint(
                    "CK_workshop_time_blocks_valid_interval",
                    "\"EndsAtUtc\" > \"StartsAtUtc\"");
            });

            entity.HasKey(x => x.Id);

            entity.Property(x => x.StartsAtUtc).IsRequired();
            entity.Property(x => x.EndsAtUtc).IsRequired();

            entity.Property(x => x.Reason)
                .IsRequired().HasMaxLength(500);

            entity.Property(x => x.CreatedAtUtc).IsRequired();

            entity.HasOne(x => x.Technician)
                .WithMany(x => x.TimeBlocks)
                .HasForeignKey(x => x.TechnicianId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(x => x.CreatedByUser)
                .WithMany()
                .HasForeignKey(x => x.CreatedByUserId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(x => new
            {
                x.TechnicianId,
                x.StartsAtUtc,
                x.EndsAtUtc
            });
        });

        // ====================================
        // REPAIR APPOINTMENTS
        // ====================================

        modelBuilder.Entity<RepairAppointment>(entity =>
        {
            entity.ToTable("repair_appointments", table =>
            {
                table.HasCheckConstraint(
                    "CK_repair_appointments_valid_interval",
                    "\"EndsAtUtc\" > \"StartsAtUtc\"");
            });

            entity.HasKey(x => x.Id);

            entity.HasOne(x => x.RepairEstimate)
                .WithMany()
                .HasForeignKey(x => x.RepairEstimateId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(x => x.Technician)
                .WithMany()
                .HasForeignKey(x => x.TechnicianId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(x => x.CreatedByUser)
                .WithMany()
                .HasForeignKey(x => x.CreatedByUserId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(x => x.CancelledByUserId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.Property(x => x.Status)
                .HasConversion<string>()
                .HasMaxLength(30).IsRequired();

            entity.Property(x => x.StartsAtUtc).IsRequired();
            entity.Property(x => x.EndsAtUtc).IsRequired();

            entity.Property(x => x.Notes)
                .IsRequired().HasMaxLength(500);

            entity.Property(x => x.CreatedAtUtc).IsRequired();

            entity.Property(x => x.CancellationReason)
                .HasMaxLength(500);

            entity.HasIndex(x => x.RepairEstimateId)
                .IsUnique()
                .HasFilter("\"CancelledAtUtc\" IS NULL");

            entity.HasIndex(x => new
            {
                x.TechnicianId,
                x.StartsAtUtc,
                x.EndsAtUtc
            });

            entity.HasIndex(x => x.CreatedAtUtc);
        });

        // ====================================
        // RENTAL FLEET
        // ====================================

        modelBuilder.Entity<RentalFleetVehicle>(entity =>
        {
            entity.ToTable("rental_fleet_vehicles", table =>
            {
                table.HasCheckConstraint(
                    "CK_rental_fleet_vehicles_positive_rate",
                    "\"DailyRate\" > 0");
            });

            entity.HasKey(x => x.Id);

            entity.Property(x => x.RegistrationNumber)
                .IsRequired().HasMaxLength(30);

            entity.HasIndex(x => x.RegistrationNumber)
                .IsUnique();

            entity.Property(x => x.Make)
                .IsRequired().HasMaxLength(100);

            entity.Property(x => x.Model)
                .IsRequired().HasMaxLength(100);

            entity.Property(x => x.Category)
                .IsRequired().HasMaxLength(60);

            entity.Property(x => x.Year).IsRequired();

            entity.Property(x => x.DailyRate)
                .HasPrecision(14, 2).IsRequired();

            entity.Property(x => x.CurrencyCode)
                .IsRequired().HasMaxLength(3);

            entity.Property(x => x.Status)
                .HasConversion<string>()
                .HasMaxLength(30).IsRequired();

            entity.Property(x => x.IsDemo).IsRequired();
            entity.Property(x => x.CreatedAtUtc).IsRequired();

            entity.HasIndex(x => new
            {
                x.Status,
                x.Category
            });
        });

        // ====================================
        // RENTAL RESERVATIONS
        // ====================================

        modelBuilder.Entity<RentalReservation>(entity =>
        {
            entity.ToTable("rental_reservations", table =>
            {
                table.HasCheckConstraint(
                    "CK_rental_reservations_valid_interval",
                    "\"EndsAtUtc\" > \"StartsAtUtc\"");

                table.HasCheckConstraint(
                    "CK_rental_reservations_valid_quote",
                    "\"ChargeableDays\" > 0 AND " +
                    "\"DailyRateSnapshot\" > 0 AND " +
                    "\"QuotedBaseAmount\" >= 0");
            });

            entity.HasKey(x => x.Id);

            entity.HasOne(x => x.RentalFleetVehicle)
                .WithMany(x => x.Reservations)
                .HasForeignKey(x => x.RentalFleetVehicleId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(x => x.LinkedRepairAppointment)
                .WithMany()
                .HasForeignKey(x => x.LinkedRepairAppointmentId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(x => x.CreatedByUser)
                .WithMany()
                .HasForeignKey(x => x.CreatedByUserId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(x => x.CancelledByUserId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.Property(x => x.CustomerReference)
                .IsRequired().HasMaxLength(64);

            entity.Property(x => x.StartsAtUtc).IsRequired();
            entity.Property(x => x.EndsAtUtc).IsRequired();

            entity.Property(x => x.Status)
                .HasConversion<string>()
                .HasMaxLength(30).IsRequired();

            entity.Property(x => x.DailyRateSnapshot)
                .HasPrecision(14, 2).IsRequired();

            entity.Property(x => x.QuotedBaseAmount)
                .HasPrecision(16, 2).IsRequired();

            entity.Property(x => x.CurrencyCodeSnapshot)
                .IsRequired().HasMaxLength(3);

            entity.Property(x => x.ChargeableDays).IsRequired();
            entity.Property(x => x.CreatedAtUtc).IsRequired();

            entity.Property(x => x.CancellationReason)
                .HasMaxLength(500);

            entity.HasIndex(x => new
            {
                x.RentalFleetVehicleId,
                x.StartsAtUtc,
                x.EndsAtUtc
            });

            entity.HasIndex(x => x.CreatedAtUtc);

            entity.HasIndex(x => x.LinkedRepairAppointmentId)
                .IsUnique()
                .HasFilter(
                    "\"LinkedRepairAppointmentId\" IS NOT NULL " +
                    "AND \"CancelledAtUtc\" IS NULL");
        });

        // ====================================
        // EARLIER RENTAL CONDITION PHOTOS
        // ====================================

        modelBuilder.Entity<RentalConditionPhoto>(entity =>
        {
            entity.ToTable("rental_condition_photos");
            entity.HasKey(x => x.Id);

            entity.Property(x => x.Stage)
                .HasConversion<string>()
                .HasMaxLength(20).IsRequired();

            entity.Property(x => x.StorageKey)
                .IsRequired().HasMaxLength(70);

            entity.HasIndex(x => x.StorageKey).IsUnique();

            entity.Property(x => x.ContentType)
                .IsRequired().HasMaxLength(50);

            entity.Property(x => x.FileSizeBytes).IsRequired();
            entity.Property(x => x.UploadedAtUtc).IsRequired();

            entity.HasOne(x => x.RentalReservation)
                .WithMany()
                .HasForeignKey(x => x.RentalReservationId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(x => x.UploadedByUser)
                .WithMany()
                .HasForeignKey(x => x.UploadedByUserId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(x => new
            {
                x.RentalReservationId,
                x.Stage,
                x.UploadedAtUtc
            });
        });

        // ====================================
        // EARLIER RENTAL AI ASSESSMENTS
        // ====================================

        modelBuilder.Entity<RentalConditionAssessment>(
            entity =>
            {
                entity.ToTable(
                    "rental_condition_assessments");

                entity.HasKey(x => x.Id);

                entity.HasOne(x => x.RentalReservation)
                    .WithMany()
                    .HasForeignKey(x => x.RentalReservationId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(x => x.RequestedByUser)
                    .WithMany()
                    .HasForeignKey(x => x.RequestedByUserId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.Property(x => x.EvidenceFingerprint)
                    .IsRequired().HasMaxLength(64);

                entity.Property(x => x.ResultJson)
                    .IsRequired().HasColumnType("jsonb");

                entity.Property(x => x.Provider)
                    .IsRequired().HasMaxLength(60);

                entity.Property(x => x.ModelName)
                    .IsRequired().HasMaxLength(150);

                entity.Property(x => x.PromptVersion)
                    .IsRequired().HasMaxLength(60);

                entity.Property(x => x.Status)
                    .IsRequired().HasMaxLength(40);

                entity.Property(x => x.CreatedAtUtc).IsRequired();

                entity.HasIndex(x => new
                {
                    x.RentalReservationId,
                    x.EvidenceFingerprint
                }).IsUnique();

                entity.HasIndex(x => x.CreatedAtUtc);
            });

        // ====================================
        // EARLIER HUMAN CONDITION REVIEWS
        // ====================================

        modelBuilder.Entity<RentalConditionReview>(entity =>
        {
            entity.ToTable("rental_condition_reviews");
            entity.HasKey(x => x.Id);

            entity.HasOne(x => x.RentalReservation)
                .WithMany()
                .HasForeignKey(x => x.RentalReservationId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(x => x.Assessment)
                .WithMany()
                .HasForeignKey(x => x.RentalConditionAssessmentId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(x => x.ReviewedByUser)
                .WithMany()
                .HasForeignKey(x => x.ReviewedByUserId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.Property(x => x.Decision)
                .HasConversion<string>()
                .HasMaxLength(50).IsRequired();

            entity.Property(x => x.Notes)
                .IsRequired().HasMaxLength(1000);

            entity.Property(x => x.ReviewedAtUtc).IsRequired();

            entity.HasIndex(x => new
            {
                x.RentalConditionAssessmentId,
                x.ReviewedAtUtc
            });

            entity.HasIndex(x => new
            {
                x.RentalReservationId,
                x.ReviewedAtUtc
            });
        });

        // ====================================
        // NEW — STAFF HANDOVER SESSIONS
        // ====================================

        modelBuilder.Entity<VehicleHandoverSession>(
            entity =>
            {
                entity.ToTable("vehicle_handover_sessions");

                entity.HasKey(x => x.Id);

                entity.HasOne(x => x.RentalReservation)
                    .WithMany()
                    .HasForeignKey(x => x.RentalReservationId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne<ApplicationUser>()
                    .WithMany()
                    .HasForeignKey(x => x.StartedByUserId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne<ApplicationUser>()
                    .WithMany()
                    .HasForeignKey(x => x.CompletedByUserId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.Property(x => x.Stage)
                    .HasConversion<string>()
                    .HasMaxLength(20).IsRequired();

                entity.Property(x => x.Progress)
                    .HasConversion<string>()
                    .HasMaxLength(30).IsRequired();

                entity.Property(x => x.CaptureView)
                    .HasConversion<string>()
                    .HasMaxLength(30);

                entity.Property(x => x.CaptureTokenHash)
                    .HasMaxLength(64);

                entity.Property(x => x.ConditionNotes)
                    .HasMaxLength(2000);

                entity.Property(x => x.StartedAtUtc)
                    .IsRequired();

                // Exactly one official pickup
                // and one official return record
                // per rental reservation.

                entity.HasIndex(x => new
                {
                    x.RentalReservationId,
                    x.Stage
                }).IsUnique();

                entity.HasIndex(x => x.StartedAtUtc);
            });

        // ====================================
        // NEW — STAFF HANDOVER PHOTOS
        // ====================================

        modelBuilder.Entity<VehicleHandoverPhoto>(entity =>
        {
            entity.ToTable("vehicle_handover_photos");

            entity.HasKey(x => x.Id);

            entity.HasOne(x => x.Session)
                .WithMany(x => x.Photos)
                .HasForeignKey(x => x.VehicleHandoverSessionId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(x => x.CapturedByUserId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.Property(x => x.View)
                .HasConversion<string>()
                .HasMaxLength(30).IsRequired();

            entity.Property(x => x.StorageKey)
                .IsRequired().HasMaxLength(70);

            entity.HasIndex(x => x.StorageKey)
                .IsUnique();

            entity.Property(x => x.ContentType)
                .IsRequired().HasMaxLength(50);

            entity.Property(x => x.Sha256)
                .IsRequired().HasMaxLength(64);

            // Reject exact duplicate image bytes
            // across official handover evidence.

            entity.HasIndex(x => x.Sha256).IsUnique();

            entity.Property(x => x.FileSizeBytes)
                .IsRequired();

            entity.Property(x => x.CapturedAtUtc)
                .IsRequired();

            // Only one photo for each required
            // vehicle view within a handover.

            entity.HasIndex(x => new
            {
                x.VehicleHandoverSessionId,
                x.View
            }).IsUnique();
        });
    }
}
