
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

using Microsoft.EntityFrameworkCore;

namespace AutoOps.Api.Models;

// ============================================
// HUMAN REVIEW DECISION TYPES
// ============================================

public enum HumanReviewDecision
{
    RequestMoreEvidence = 1,
    Reject = 2,
    Approve = 3
}

// ============================================
// INSPECTION HUMAN REVIEW AUDIT RECORD
// ============================================

[Table("inspection_human_reviews")]
[Index(nameof(InspectionReportId), nameof(CreatedAtUtc))]
public sealed class InspectionHumanReview
{
    // Unique audit record ID
    [Key]
    public Guid Id { get; set; } = Guid.NewGuid();

    // Inspection being reviewed
    public Guid InspectionReportId { get; set; }

    public InspectionReport InspectionReport { get; set; } = null!;

    // Authenticated staff member who made the decision
    public Guid ReviewedByUserId { get; set; }

    // Human decision
    public HumanReviewDecision Decision { get; set; }

    // Mandatory explanation
    [Required]
    [MaxLength(2000)]
    public string Reason { get; set; } = "";

    // Exact AI results considered during review
    public Guid? SourceVisionRunId { get; set; }

    public Guid? SourceTriageRunId { get; set; }

    // Server-generated UTC audit timestamp
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}
