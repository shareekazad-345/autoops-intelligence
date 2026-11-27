
namespace AutoOps.Api.Models;

// ========================================
// INSPECTION WORKFLOW STATUS
// ========================================

public enum InspectionStatus
{
    Submitted,
    UnderReview,
    Approved,
    Rejected
}

// ========================================
// INSPECTION REPORT ENTITY
// ========================================

public class InspectionReport
{
    // Unique report identifier
    public Guid Id { get; set; } = Guid.NewGuid();

    // Vehicle being inspected
    public Guid VehicleId { get; set; }

    public Vehicle Vehicle { get; set; } = null!;

    // Staff member who submitted the report
    public Guid CreatedByUserId { get; set; }

    public ApplicationUser CreatedByUser { get; set; } = null!;

    // Damaged part of the vehicle
    public string DamageArea { get; set; } = string.Empty;

    // Description of the damage
    public string Description { get; set; } = string.Empty;

    // New reports begin as Submitted
    public InspectionStatus Status { get; set; } =
        InspectionStatus.Submitted;

    // Timestamp in UTC
    public DateTime CreatedAtUtc { get; set; } =
        DateTime.UtcNow;
}
