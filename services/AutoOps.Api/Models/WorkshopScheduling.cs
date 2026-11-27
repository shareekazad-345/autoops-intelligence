
namespace AutoOps.Api.Models;

// ============================================
// WORKSHOP TECHNICIAN
// ============================================

public sealed class WorkshopTechnician
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string FullName { get; set; } = "";

    public string Specialty { get; set; } = "General";

    public bool IsActive { get; set; } = true;

    public DateTime CreatedAtUtc { get; set; }
        = DateTime.UtcNow;

    public ICollection<WorkshopTimeBlock> TimeBlocks
        { get; set; } = new List<WorkshopTimeBlock>();
}

// ============================================
// TECHNICIAN UNAVAILABLE TIME
// ============================================

// This represents blocked calendar time,
// such as leave, training or unavailable hours.
//
// It is NOT a repair booking.
// Actual repair appointments will be linked
// to approved work orders in the next stage.

public sealed class WorkshopTimeBlock
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid TechnicianId { get; set; }

    public WorkshopTechnician Technician { get; set; }
        = null!;

    public DateTime StartsAtUtc { get; set; }

    public DateTime EndsAtUtc { get; set; }

    public string Reason { get; set; } = "";

    public Guid CreatedByUserId { get; set; }

    public ApplicationUser CreatedByUser { get; set; }
        = null!;

    public DateTime CreatedAtUtc { get; set; }
        = DateTime.UtcNow;

    public DateTime? CancelledAtUtc { get; set; }
}
