
namespace AutoOps.Api.Models;

// ============================================
// AUTOOPS — RENTAL FLEET MODELS
// ============================================

public enum RentalFleetStatus
{
    Active,
    Maintenance,
    Retired
}

public enum RentalReservationStatus
{
    Reserved,
    Cancelled
}

// ============================================
// RENTAL VEHICLE
// ============================================
//
// Separate from customer-owned Vehicle.
// A vehicle can be rented only when Active.
// ============================================

public sealed class RentalFleetVehicle
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string RegistrationNumber { get; set; } = "";

    public string Make { get; set; } = "";

    public string Model { get; set; } = "";

    public int Year { get; set; }

    public string Category { get; set; } = "Economy";

    public decimal DailyRate { get; set; }

    public string CurrencyCode { get; set; } = "LKR";

    public RentalFleetStatus Status { get; set; }
        = RentalFleetStatus.Active;

    public bool IsDemo { get; set; }

    public DateTime CreatedAtUtc { get; set; }
        = DateTime.UtcNow;

    public ICollection<RentalReservation> Reservations
        { get; set; } = new List<RentalReservation>();
}

// ============================================
// RENTAL RESERVATION
// ============================================
//
// Independent rental:
// LinkedRepairAppointmentId = null
//
// Replacement rental:
// LinkedRepairAppointmentId references a
// confirmed repair appointment.
//
// The customer reference is an opaque booking
// reference, NOT personal identity verification.
// ============================================

public sealed class RentalReservation
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid RentalFleetVehicleId { get; set; }

    public RentalFleetVehicle RentalFleetVehicle
        { get; set; } = null!;

    public Guid? LinkedRepairAppointmentId { get; set; }

    public RepairAppointment? LinkedRepairAppointment
        { get; set; }

    public string CustomerReference { get; set; } = "";

    public DateTime StartsAtUtc { get; set; }

    public DateTime EndsAtUtc { get; set; }

    public RentalReservationStatus Status { get; set; }
        = RentalReservationStatus.Reserved;

    // Quoted base price, not a paid invoice.

    public decimal DailyRateSnapshot { get; set; }

    public int ChargeableDays { get; set; }

    public decimal QuotedBaseAmount { get; set; }

    public string CurrencyCodeSnapshot { get; set; } = "LKR";

    // Audit information.

    public Guid CreatedByUserId { get; set; }

    public ApplicationUser CreatedByUser
        { get; set; } = null!;

    public DateTime CreatedAtUtc { get; set; }
        = DateTime.UtcNow;

    public DateTime? CancelledAtUtc { get; set; }

    public Guid? CancelledByUserId { get; set; }

    public string? CancellationReason { get; set; }
}
