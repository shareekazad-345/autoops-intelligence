
using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;

namespace AutoOps.Api.Models;

public enum RepairEstimateStatus
{
    Draft = 1,
    Finalized = 2,
    Cancelled = 3
}

public sealed class RepairEstimate
{
    public Guid Id { get; set; } = Guid.NewGuid();

    // The inspection being estimated.
    public Guid InspectionReportId { get; set; }

    public InspectionReport InspectionReport { get; set; }
        = null!;

    // Human approval used to authorize the estimate.
    public Guid SourceHumanReviewId { get; set; }

    public InspectionHumanReview SourceHumanReview { get; set; }
        = null!;

    // The AI evidence on which the approval was based.
    public Guid SourceVisionRunId { get; set; }

    public Guid SourceTriageRunId { get; set; }

    // Optional Agent 3 AI recommendation.
    public Guid? SourceEstimatorRunId { get; set; }

    // The authenticated user who created this estimate.
    public Guid CreatedByUserId { get; set; }

    public ApplicationUser CreatedByUser { get; set; }
        = null!;

    public RepairEstimateStatus Status { get; set; } =
        RepairEstimateStatus.Draft;

    [Required]
    [MaxLength(3)]
    public string CurrencyCode { get; set; } = "";

    [Precision(16, 2)]
    public decimal PartsSubtotal { get; set; }

    [Precision(16, 2)]
    public decimal LaborSubtotal { get; set; }

    [Precision(16, 2)]
    public decimal TotalAmount { get; set; }

    public DateTime CreatedAtUtc { get; set; } =
        DateTime.UtcNow;

    public DateTime UpdatedAtUtc { get; set; } =
        DateTime.UtcNow;

    public ICollection<RepairEstimateLine> Lines { get; set; }
        = new List<RepairEstimateLine>();
}
