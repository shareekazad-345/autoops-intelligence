
namespace AutoOps.Api.Models;

// ============================================
// AUTOOPS — RENTAL CONDITION INSPECTIONS
// ============================================

public enum RentalConditionStage
{
    Pickup,
    Return
}

public enum RentalConditionReviewDecision
{
    NoVisibleChangeConfirmed,
    PossibleChangeRecorded,
    MoreEvidenceRequired
}

// ============================================
// PRIVATE RENTAL CONDITION PHOTOGRAPH
// ============================================

public sealed class RentalConditionPhoto
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid RentalReservationId { get; set; }

    public RentalReservation RentalReservation { get; set; }
        = null!;

    public RentalConditionStage Stage { get; set; }

    public string StorageKey { get; set; } = "";

    public string ContentType { get; set; } = "";

    public long FileSizeBytes { get; set; }

    public Guid UploadedByUserId { get; set; }

    public ApplicationUser UploadedByUser { get; set; }
        = null!;

    public DateTime UploadedAtUtc { get; set; }
        = DateTime.UtcNow;
}

// ============================================
// GEMINI CONDITION COMPARISON RECORD
// ============================================

public sealed class RentalConditionAssessment
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid RentalReservationId { get; set; }

    public RentalReservation RentalReservation { get; set; }
        = null!;

    // SHA-256 of the exact uploaded photo IDs.
    // Used to identify repeated analysis.

    public string EvidenceFingerprint { get; set; } = "";

    // Valid structured Gemini JSON.

    public string ResultJson { get; set; } = "{}";

    public string Provider { get; set; } = "Gemini";

    public string ModelName { get; set; } = "";

    public string PromptVersion { get; set; } =
        "rental-condition-v1";

    public string Status { get; set; } =
        "NeedsHumanReview";

    public Guid RequestedByUserId { get; set; }

    public ApplicationUser RequestedByUser { get; set; }
        = null!;

    public DateTime CreatedAtUtc { get; set; }
        = DateTime.UtcNow;
}

// ============================================
// HUMAN CONDITION REVIEW
// ============================================

public sealed class RentalConditionReview
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid RentalReservationId { get; set; }

    public RentalReservation RentalReservation { get; set; }
        = null!;

    public Guid RentalConditionAssessmentId { get; set; }

    public RentalConditionAssessment Assessment { get; set; }
        = null!;

    public RentalConditionReviewDecision Decision
        { get; set; }

    public string Notes { get; set; } = "";

    public Guid ReviewedByUserId { get; set; }

    public ApplicationUser ReviewedByUser { get; set; }
        = null!;

    public DateTime ReviewedAtUtc { get; set; }
        = DateTime.UtcNow;
}

// ============================================
// STRUCTURED GEMINI RESPONSE
// ============================================

public sealed class RentalConditionComparison
{
    // NoClearVisibleChange
    // PossibleVisibleChange
    // Inconclusive

    public string ComparisonStatus { get; set; } =
        "Inconclusive";

    public string Summary { get; set; } = "";

    public List<string> PotentialChanges { get; set; } =
        new();

    public List<string> EvidenceLimitations { get; set; } =
        new();

    public string RecommendedAction { get; set; } = "";
}
