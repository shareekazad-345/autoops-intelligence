
namespace AutoOps.Api.Models;

// ============================================
// AUTOOPS — VERIFIED HANDOVER FOUNDATION
// ============================================

public enum HandoverStage
{
    Pickup,
    Return
}

public enum HandoverProgress
{
    InProgress,
    StaffRecorded
}

public enum HandoverView
{
    Front,
    FrontLeft,
    Left,
    RearLeft,
    Rear,
    RearRight,
    Right,
    FrontRight,
    Interior,
    Odometer
}

// ============================================
// STAFF INSPECTION SESSION
// ============================================

public sealed class VehicleHandoverSession
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid RentalReservationId { get; set; }

    public RentalReservation RentalReservation { get; set; }
        = null!;

    public HandoverStage Stage { get; set; }

    public HandoverProgress Progress { get; set; }
        = HandoverProgress.InProgress;

    public Guid StartedByUserId { get; set; }

    public DateTime StartedAtUtc { get; set; }
        = DateTime.UtcNow;

    // One short-lived request for one photo.
    // Only the hash is stored.

    public string? CaptureTokenHash { get; set; }

    public HandoverView? CaptureView { get; set; }

    public DateTime? CaptureExpiresAtUtc { get; set; }

    // Completed by authorized staff.

    public Guid? CompletedByUserId { get; set; }

    public DateTime? CompletedAtUtc { get; set; }

    public string? ConditionNotes { get; set; }

    public int? OdometerReading { get; set; }

    public int? FuelLevelPercent { get; set; }

    public bool RegistrationConfirmed { get; set; }

    public bool CoverageConfirmed { get; set; }

    public bool PhysicalChecksConfirmed { get; set; }

    public ICollection<VehicleHandoverPhoto> Photos
        { get; set; } = new List<VehicleHandoverPhoto>();
}

// ============================================
// IMMUTABLE PHOTO EVIDENCE RECORD
// ============================================

public sealed class VehicleHandoverPhoto
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid VehicleHandoverSessionId { get; set; }

    public VehicleHandoverSession Session { get; set; }
        = null!;

    public HandoverView View { get; set; }

    public string StorageKey { get; set; } = "";

    public string ContentType { get; set; } = "image/jpeg";

    public long FileSizeBytes { get; set; }

    public string Sha256 { get; set; } = "";

    public Guid CapturedByUserId { get; set; }

    public DateTime CapturedAtUtc { get; set; }
        = DateTime.UtcNow;
}
