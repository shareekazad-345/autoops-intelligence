
namespace AutoOps.Api.Models;

// ============================================
// REPAIR APPOINTMENT STATUS
// ============================================

public enum RepairAppointmentStatus
{
    Confirmed,
    Cancelled
}

// ============================================
// REAL WORKSHOP REPAIR APPOINTMENT
// ============================================

public sealed class RepairAppointment
{
    public Guid Id { get; set; } = Guid.NewGuid();

    // A saved, authorized repair estimate.

    public Guid RepairEstimateId { get; set; }

    public RepairEstimate RepairEstimate { get; set; }
        = null!;

    // The assigned workshop technician.

    public Guid TechnicianId { get; set; }

    public WorkshopTechnician Technician { get; set; }
        = null!;

    // All appointment times are stored in UTC.

    public DateTime StartsAtUtc { get; set; }

    public DateTime EndsAtUtc { get; set; }

    // Appointment lifecycle.

    public RepairAppointmentStatus Status { get; set; }
        = RepairAppointmentStatus.Confirmed;

    public string Notes { get; set; } = "";

    // Staff audit information.

    public Guid CreatedByUserId { get; set; }

    public ApplicationUser CreatedByUser { get; set; }
        = null!;

    public DateTime CreatedAtUtc { get; set; }
        = DateTime.UtcNow;

    public DateTime? CancelledAtUtc { get; set; }

    public Guid? CancelledByUserId { get; set; }

    public string? CancellationReason { get; set; }
}
