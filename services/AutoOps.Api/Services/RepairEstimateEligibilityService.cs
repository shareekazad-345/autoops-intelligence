
using System.Text.Json;

using AutoOps.Api.Data;
using AutoOps.Api.Models;

using Microsoft.EntityFrameworkCore;

namespace AutoOps.Api.Services;

// ============================================
// SHARED REPAIR ELIGIBILITY RESULT
// ============================================

public sealed class RepairEstimateEligibilityResult
{
    public Guid InspectionId { get; init; }

    public string InspectionStatus { get; init; } = "";

    public IReadOnlyList<string> BlockingReasons { get; init; }
        = Array.Empty<string>();

    public bool CanCreateEstimate =>
        BlockingReasons.Count == 0;

    public string EligibilityStatus =>
        CanCreateEstimate
            ? "EligibleForEstimate"
            : "Blocked";

    public Guid? SourceVisionRunId { get; init; }

    public Guid? SourceTriageRunId { get; init; }

    public Guid? LatestHumanReviewId { get; init; }

    public string? LatestHumanDecision { get; init; }

    public DateTime CheckedAtUtc { get; init; }
}

// ============================================
// CENTRALIZED REPAIR ELIGIBILITY SERVICE
// ============================================

public sealed class RepairEstimateEligibilityService
{
    private readonly AutoOpsDbContext _db;

    public RepairEstimateEligibilityService(
        AutoOpsDbContext db)
    {
        _db = db;
    }

    // ========================================
    // CHECK REPAIR ESTIMATION ELIGIBILITY
    // ========================================

    // Returns null only when the inspection
    // does not exist.
    //
    // This service is used by:
    // 1. GET eligibility endpoint
    // 2. POST formal estimate creation
    // 3. Future real Agent 3 workflow

    public async Task<RepairEstimateEligibilityResult?>
        CheckAsync(
            Guid inspectionId,
            CancellationToken cancellationToken = default)
    {
        var blockers = new List<string>();

        // ====================================
        // 1. INSPECTION MUST EXIST
        // ====================================

        var inspection = await _db.InspectionReports
            .AsNoTracking()
            .FirstOrDefaultAsync(
                x => x.Id == inspectionId,
                cancellationToken);

        if (inspection == null)
        {
            return null;
        }

        var inspectionStatus =
            inspection.Status.ToString();

        if (inspectionStatus != "Approved")
        {
            blockers.Add(
                "The inspection has not received an authorized approval.");
        }

        // ====================================
        // 2. LATEST USABLE VISION RUN
        // ====================================

        var visionRun = await _db.AiAgentRuns
            .AsNoTracking()
            .Where(x =>
                x.InspectionReportId == inspectionId &&
                x.AgentType == AiAgentType.DamageVision &&
                (
                    x.Status == AiRunStatus.Completed ||
                    x.Status == AiRunStatus.NeedsMoreEvidence
                ) &&
                x.ResultJson != null)
            .OrderByDescending(x => x.CreatedAtUtc)
            .ThenByDescending(x => x.Id)
            .FirstOrDefaultAsync(cancellationToken);

        if (visionRun == null ||
            visionRun.Status != AiRunStatus.Completed ||
            !visionRun.CompletedAtUtc.HasValue)
        {
            blockers.Add(
                "A completed Damage Vision assessment is required.");
        }

        // ====================================
        // 3. LATEST USABLE TRIAGE RUN
        // ====================================

        var triageRun = await _db.AiAgentRuns
            .AsNoTracking()
            .Where(x =>
                x.InspectionReportId == inspectionId &&
                x.AgentType == AiAgentType.DamageTriage &&
                (
                    x.Status == AiRunStatus.Completed ||
                    x.Status == AiRunStatus.NeedsMoreEvidence
                ) &&
                x.ResultJson != null)
            .OrderByDescending(x => x.CreatedAtUtc)
            .ThenByDescending(x => x.Id)
            .FirstOrDefaultAsync(cancellationToken);

        if (triageRun == null ||
            triageRun.Status != AiRunStatus.Completed ||
            !triageRun.CompletedAtUtc.HasValue)
        {
            blockers.Add(
                "A completed Damage Triage assessment is required.");
        }

        // ====================================
        // 4. LATEST HUMAN REVIEW
        // ====================================

        var humanReview =
            await _db.InspectionHumanReviews
                .AsNoTracking()
                .Where(x =>
                    x.InspectionReportId == inspectionId)
                .OrderByDescending(x => x.CreatedAtUtc)
                .ThenByDescending(x => x.Id)
                .FirstOrDefaultAsync(cancellationToken);

        if (humanReview == null ||
            humanReview.Decision != HumanReviewDecision.Approve)
        {
            blockers.Add(
                "The latest human review must explicitly approve the inspection.");
        }

        // The human approval must refer to
        // the current AI assessments.

        if (humanReview != null)
        {
            if (visionRun == null ||
                humanReview.SourceVisionRunId != visionRun.Id)
            {
                blockers.Add(
                    "Human approval does not reference the latest Vision assessment.");
            }

            if (triageRun == null ||
                humanReview.SourceTriageRunId != triageRun.Id)
            {
                blockers.Add(
                    "Human approval does not reference the latest Triage assessment.");
            }
        }

        // ====================================
        // 5. TRIAGE SAFETY RULES
        // ====================================

        if (triageRun != null)
        {
            if (!TryReadTriage(
                    triageRun.ResultJson,
                    out var triage))
            {
                blockers.Add(
                    "The saved Triage result is invalid or incomplete.");
            }
            else
            {
                if (visionRun == null ||
                    triage.SourceVisionRunId != visionRun.Id)
                {
                    blockers.Add(
                        "Triage is not linked to the latest Vision assessment.");
                }

                if (triage.IdentityConcern)
                {
                    blockers.Add(
                        "Vehicle identity requires verification.");
                }

                if (!triage.EvidenceSufficient)
                {
                    blockers.Add(
                        "Inspection evidence is insufficient.");
                }

                if (triage.BlocksRepairEstimation)
                {
                    blockers.Add(
                        "Damage Triage has blocked repair estimation.");
                }

                if (!triage.RequiresHumanReview)
                {
                    blockers.Add(
                        "The Triage result does not satisfy the human review policy.");
                }

                // Preserve the existing policy:
                // only StandardReview proceeds.
                //
                // Other priorities remain blocked
                // until an explicit review policy
                // is implemented for them.

                if (triage.Priority != "StandardReview")
                {
                    blockers.Add(
                        "Triage priority still requires verification or safety review.");
                }
            }
        }

        // ====================================
        // 6. PHOTOGRAPHIC EVIDENCE
        // ====================================

        var photographs = await _db.InspectionImages
            .AsNoTracking()
            .Where(x =>
                x.InspectionReportId == inspectionId)
            .Select(x => new
            {
                x.Id,
                x.UploadedAtUtc
            })
            .ToListAsync(cancellationToken);

        if (photographs.Count == 0)
        {
            blockers.Add(
                "At least one inspection photograph is required.");
        }

        if (visionRun != null)
        {
            var linkedIds =
                await _db.AiAgentRunEvidences
                    .AsNoTracking()
                    .Where(x =>
                        x.AiAgentRunId == visionRun.Id)
                    .Select(x => x.InspectionImageId)
                    .ToListAsync(cancellationToken);

            var evidenceIds = linkedIds.ToHashSet();

            if (evidenceIds.Count == 0)
            {
                blockers.Add(
                    "Vision analysis has no linked photograph evidence.");
            }

            // All currently attached photographs
            // must be represented in the latest
            // Vision execution.

            if (photographs.Any(
                    x => !evidenceIds.Contains(x.Id)))
            {
                blockers.Add(
                    "Some photographs were not analyzed by the latest Vision run.");
            }

            // Newly uploaded evidence invalidates
            // an older AI analysis.

            if (photographs.Any(
                    x =>
                        x.UploadedAtUtc >
                        visionRun.CreatedAtUtc))
            {
                blockers.Add(
                    "Photographs changed after Vision analysis. Run Vision and Triage again.");
            }
        }

        // ====================================
        // 7. HUMAN REVIEW MUST BE CURRENT
        // ====================================

        if (humanReview != null)
        {
            if (visionRun?.CompletedAtUtc is DateTime visionEnd &&
                humanReview.CreatedAtUtc < visionEnd)
            {
                blockers.Add(
                    "Human approval predates Vision analysis.");
            }

            if (triageRun?.CompletedAtUtc is DateTime triageEnd &&
                humanReview.CreatedAtUtc < triageEnd)
            {
                blockers.Add(
                    "Human approval predates Triage analysis.");
            }
        }

        // ====================================
        // 8. PREVENT MULTIPLE ACTIVE ESTIMATES
        // ====================================

        var existingEstimate =
            await _db.RepairEstimates
                .AsNoTracking()
                .AnyAsync(
                    x =>
                        x.InspectionReportId == inspectionId &&
                        x.Status != RepairEstimateStatus.Cancelled,
                    cancellationToken);

        if (existingEstimate)
        {
            blockers.Add(
                "An active repair estimate already exists for this inspection.");
        }

        // ====================================
        // 9. RETURN ONE SHARED DECISION
        // ====================================

        return new RepairEstimateEligibilityResult
        {
            InspectionId = inspectionId,
            InspectionStatus = inspectionStatus,

            BlockingReasons = blockers
                .Distinct()
                .ToArray(),

            SourceVisionRunId = visionRun?.Id,
            SourceTriageRunId = triageRun?.Id,

            LatestHumanReviewId = humanReview?.Id,

            LatestHumanDecision =
                humanReview?.Decision.ToString(),

            CheckedAtUtc = DateTime.UtcNow
        };
    }

    // ========================================
    // STRICT TRIAGE RESULT MODEL
    // ========================================

    private sealed class TriageSnapshot
    {
        public Guid SourceVisionRunId { get; init; }

        public string Priority { get; init; } = "";

        public bool IdentityConcern { get; init; }

        public bool EvidenceSufficient { get; init; }

        public bool BlocksRepairEstimation { get; init; }

        public bool RequiresHumanReview { get; init; }
    }

    // ========================================
    // PARSE SAVED TRIAGE JSON
    // ========================================

    private static bool TryReadTriage(
        string? json,
        out TriageSnapshot result)
    {
        result = new TriageSnapshot();

        if (string.IsNullOrWhiteSpace(json))
        {
            return false;
        }

        try
        {
            using var document =
                JsonDocument.Parse(json);

            var root = document.RootElement;

            if (root.ValueKind != JsonValueKind.Object)
            {
                return false;
            }

            // Support the existing wrapped result.

            if (root.TryGetProperty(
                    "triage",
                    out var nested))
            {
                root = nested;
            }

            if (root.ValueKind != JsonValueKind.Object)
            {
                return false;
            }

            if (!root.TryGetProperty(
                    "sourceVisionRunId",
                    out var source) ||
                source.ValueKind != JsonValueKind.String ||
                !Guid.TryParse(
                    source.GetString(),
                    out var visionId))
            {
                return false;
            }

            if (!root.TryGetProperty(
                    "priority",
                    out var priority) ||
                priority.ValueKind != JsonValueKind.String)
            {
                return false;
            }

            if (!ReadBoolean(
                    root,
                    "identityConcern",
                    out var identityConcern) ||
                !ReadBoolean(
                    root,
                    "evidenceSufficient",
                    out var evidenceSufficient) ||
                !ReadBoolean(
                    root,
                    "blocksRepairEstimation",
                    out var blocksRepairEstimation) ||
                !ReadBoolean(
                    root,
                    "requiresHumanReview",
                    out var requiresHumanReview))
            {
                return false;
            }

            result = new TriageSnapshot
            {
                SourceVisionRunId = visionId,

                Priority =
                    priority.GetString() ?? "",

                IdentityConcern = identityConcern,

                EvidenceSufficient = evidenceSufficient,

                BlocksRepairEstimation =
                    blocksRepairEstimation,

                RequiresHumanReview =
                    requiresHumanReview
            };

            return true;
        }
        catch (JsonException)
        {
            // Invalid JSON never authorizes
            // repair estimation.
            return false;
        }
    }

    private static bool ReadBoolean(
        JsonElement root,
        string propertyName,
        out bool value)
    {
        value = false;

        if (!root.TryGetProperty(
                propertyName,
                out var property))
        {
            return false;
        }

        if (property.ValueKind == JsonValueKind.True)
        {
            value = true;
            return true;
        }

        if (property.ValueKind == JsonValueKind.False)
        {
            value = false;
            return true;
        }

        return false;
    }
}
