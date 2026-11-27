
using AutoOps.Api.Data;
using AutoOps.Api.Models;

using Microsoft.EntityFrameworkCore;

namespace AutoOps.Api.Services;

// ============================================
// WORKFLOW AGENT STATUS
// ============================================

public sealed class WorkflowAgentSnapshot
{
    public Guid Id { get; init; }

    public string Status { get; init; } = "";

    public DateTime CreatedAtUtc { get; init; }
}

// ============================================
// COMPLETE WORKFLOW STATUS
// ============================================

public sealed class AutoOpsWorkflowSnapshot
{
    public Guid InspectionId { get; init; }

    public string RegistrationNumber { get; init; } = "";

    public string InspectionStatus { get; init; } = "";

    public int PhotographCount { get; init; }

    public string CurrentStage { get; init; } = "";

    public string NextAction { get; init; } = "";

    public bool CanCreateEstimate { get; init; }

    public bool CanRunAgent3 { get; init; }

    // Agent 4 is not yet implemented.
    public bool CanScheduleRepair { get; init; } = false;

    public WorkflowAgentSnapshot? Agent1Vision { get; init; }

    public WorkflowAgentSnapshot? Agent2Triage { get; init; }

    public WorkflowAgentSnapshot? Agent3Estimator { get; init; }

    public WorkflowAgentSnapshot? Agent4Coordinator { get; init; }

    public Guid? LatestHumanReviewId { get; init; }

    public string? LatestHumanDecision { get; init; }

    public Guid? LatestEstimateId { get; init; }

    public IReadOnlyList<string> BlockingReasons { get; init; }
        = Array.Empty<string>();

    public DateTime CheckedAtUtc { get; init; }
}

// ============================================
// AUTOOPS WORKFLOW ORCHESTRATOR
// ============================================

public sealed class AutoOpsWorkflowOrchestrator
{
    private readonly AutoOpsDbContext _db;

    private readonly RepairEstimateEligibilityService
        _eligibility;

    public AutoOpsWorkflowOrchestrator(
        AutoOpsDbContext db,
        RepairEstimateEligibilityService eligibility)
    {
        _db = db;
        _eligibility = eligibility;
    }

    // ========================================
    // GET COMPLETE WORKFLOW STATUS
    // ========================================

    public async Task<AutoOpsWorkflowSnapshot?>
        GetStatusAsync(
            Guid inspectionId,
            CancellationToken cancellationToken = default)
    {
        // ====================================
        // 1. LOAD THE INSPECTION
        // ====================================

        var inspection = await _db.InspectionReports
            .AsNoTracking()
            .Include(x => x.Vehicle)
            .FirstOrDefaultAsync(
                x => x.Id == inspectionId,
                cancellationToken);

        if (inspection == null)
        {
            return null;
        }

        // ====================================
        // 2. USE THE SHARED ELIGIBILITY POLICY
        // ====================================

        // The orchestrator does not invent
        // new estimation approval rules.
        //
        // It uses our existing central service.

        var eligibility = await _eligibility.CheckAsync(
            inspectionId,
            cancellationToken);

        if (eligibility == null)
        {
            return null;
        }

        // ====================================
        // 3. LOAD INSPECTION PHOTOGRAPHS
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

        // ====================================
        // 4. LOAD LATEST AGENT 1 RUN
        // ====================================

        var vision = await _db.AiAgentRuns
            .AsNoTracking()
            .Where(x =>
                x.InspectionReportId == inspectionId &&
                x.AgentType == AiAgentType.DamageVision)
            .OrderByDescending(x => x.CreatedAtUtc)
            .ThenByDescending(x => x.Id)
            .FirstOrDefaultAsync(cancellationToken);

        // ====================================
        // 5. LOAD LATEST AGENT 2 RUN
        // ====================================

        var triage = await _db.AiAgentRuns
            .AsNoTracking()
            .Where(x =>
                x.InspectionReportId == inspectionId &&
                x.AgentType == AiAgentType.DamageTriage)
            .OrderByDescending(x => x.CreatedAtUtc)
            .ThenByDescending(x => x.Id)
            .FirstOrDefaultAsync(cancellationToken);

        // ====================================
        // 6. LOAD LATEST AGENT 3 RUN
        // ====================================

        var estimator = await _db.AiAgentRuns
            .AsNoTracking()
            .Where(x =>
                x.InspectionReportId == inspectionId &&
                x.AgentType == AiAgentType.RepairEstimator)
            .OrderByDescending(x => x.CreatedAtUtc)
            .ThenByDescending(x => x.Id)
            .FirstOrDefaultAsync(cancellationToken);

        // ====================================
        // 7. LOAD LATEST AGENT 4 RUN
        // ====================================

        var coordinator = await _db.AiAgentRuns
            .AsNoTracking()
            .Where(x =>
                x.InspectionReportId == inspectionId &&
                x.AgentType ==
                    AiAgentType.WorkshopCoordinator)
            .OrderByDescending(x => x.CreatedAtUtc)
            .ThenByDescending(x => x.Id)
            .FirstOrDefaultAsync(cancellationToken);

        // ====================================
        // 8. LOAD HUMAN REVIEW
        // ====================================

        var humanReview =
            await _db.InspectionHumanReviews
                .AsNoTracking()
                .Where(x =>
                    x.InspectionReportId == inspectionId)
                .OrderByDescending(x => x.CreatedAtUtc)
                .ThenByDescending(x => x.Id)
                .FirstOrDefaultAsync(cancellationToken);

        // ====================================
        // 9. LOAD LATEST ACTIVE ESTIMATE
        // ====================================

        var estimate = await _db.RepairEstimates
            .AsNoTracking()
            .Where(x =>
                x.InspectionReportId == inspectionId &&
                x.Status != RepairEstimateStatus.Cancelled)
            .OrderByDescending(x => x.CreatedAtUtc)
            .ThenByDescending(x => x.Id)
            .FirstOrDefaultAsync(cancellationToken);

        // ====================================
        // 10. CHECK VISION EVIDENCE FRESHNESS
        // ====================================

        var visionEvidenceIsCurrent = false;

        if (vision != null &&
            vision.Status == AiRunStatus.Completed &&
            vision.CompletedAtUtc.HasValue)
        {
            var linkedPhotoIds =
                await _db.AiAgentRunEvidences
                    .AsNoTracking()
                    .Where(x =>
                        x.AiAgentRunId == vision.Id)
                    .Select(x => x.InspectionImageId)
                    .ToListAsync(cancellationToken);

            var linkedSet = linkedPhotoIds.ToHashSet();

            visionEvidenceIsCurrent =
                photographs.Count > 0 &&
                linkedSet.Count > 0 &&
                photographs.All(x =>
                    linkedSet.Contains(x.Id) &&
                    x.UploadedAtUtc <= vision.CreatedAtUtc);
        }

        // ====================================
        // 11. DETERMINE WORKFLOW STAGE
        // ====================================

        string stage;
        string nextAction;

        var humanDecision =
            humanReview?.Decision.ToString();

        if (photographs.Count == 0)
        {
            stage = "AwaitingEvidence";

            nextAction =
                "Upload inspection photographs before running Damage Vision.";
        }
        else if (vision == null)
        {
            stage = "AwaitingVision";

            nextAction =
                "Run Agent 1 to analyze the inspection photographs.";
        }
        else if (
            vision.Status == AiRunStatus.Running ||
            vision.Status == AiRunStatus.Queued)
        {
            stage = "VisionInProgress";

            nextAction =
                "Check the status of the current Damage Vision execution.";
        }
        else if (
            vision.Status == AiRunStatus.NeedsMoreEvidence)
        {
            stage = "AwaitingEvidence";

            nextAction =
                "Provide the additional photographs requested by Damage Vision.";
        }
        else if (!visionEvidenceIsCurrent)
        {
            stage = "AwaitingVision";

            nextAction =
                "Run Damage Vision again using the current inspection photographs.";
        }
        else if (triage == null)
        {
            stage = "AwaitingTriage";

            nextAction =
                "Run Agent 2 using the latest Damage Vision assessment.";
        }
        else if (
            triage.Status == AiRunStatus.Running ||
            triage.Status == AiRunStatus.Queued)
        {
            stage = "TriageInProgress";

            nextAction =
                "Check the status of the current Damage Triage execution.";
        }
        else if (
            triage.Status == AiRunStatus.NeedsMoreEvidence)
        {
            stage = "AwaitingEvidence";

            nextAction =
                "Resolve the evidence or identity concerns identified by Damage Triage.";
        }
        else if (
            triage.Status != AiRunStatus.Completed ||
            !triage.CompletedAtUtc.HasValue ||
            triage.CreatedAtUtc <
                vision.CompletedAtUtc!.Value)
        {
            stage = "AwaitingTriage";

            nextAction =
                "Run Damage Triage again for the latest Vision assessment.";
        }
        else if (
            string.Equals(
                humanDecision,
                "RequestMoreEvidence",
                StringComparison.OrdinalIgnoreCase))
        {
            stage = "AwaitingEvidence";

            nextAction =
                "Provide the evidence requested by the human reviewer, then repeat Vision and Triage.";
        }
        else if (
            string.Equals(
                humanDecision,
                "Reject",
                StringComparison.OrdinalIgnoreCase) ||
            string.Equals(
                humanDecision,
                "Rejected",
                StringComparison.OrdinalIgnoreCase))
        {
            stage = "Rejected";

            nextAction =
                "The latest human decision rejected this inspection. Follow the authorized review process.";
        }
        else if (
            humanReview == null ||
            humanReview.Decision != HumanReviewDecision.Approve)
        {
            stage = "AwaitingHumanReview";

            nextAction =
                "An authorized reviewer must assess the current Vision and Triage results.";
        }
        else if (
            estimate != null &&
            eligibility.BlockingReasons.All(x =>
                x ==
                "An active repair estimate already exists for this inspection."))
        {
            // This is an advisory state.
            // Technician confirmation is not
            // implemented yet.

            stage = "AwaitingTechnicianConfirmation";

            nextAction =
                "Review the existing estimate and implement technician confirmation before proceeding to scheduling.";
        }
        else if (!eligibility.CanCreateEstimate)
        {
            stage = "PausedForReview";

            nextAction =
                "Resolve the outstanding eligibility blockers before allowing repair estimation.";
        }
        else
        {
            stage = "ReadyForEstimation";

            nextAction =
                "Check genuine catalog price verification and run Agent 3 for professional review.";
        }

        // ====================================
        // 12. RETURN SHARED WORKFLOW STATUS
        // ====================================

        return new AutoOpsWorkflowSnapshot
        {
            InspectionId = inspectionId,

            RegistrationNumber =
                inspection.Vehicle.RegistrationNumber,

            InspectionStatus =
                inspection.Status.ToString(),

            PhotographCount = photographs.Count,

            CurrentStage = stage,

            NextAction = nextAction,

            CanCreateEstimate =
                eligibility.CanCreateEstimate,

            CanRunAgent3 =
                eligibility.CanCreateEstimate &&
                stage == "ReadyForEstimation",

            // Agent 4 is not implemented.
            // No scheduling can be authorized.

            CanScheduleRepair = false,

            Agent1Vision = ToSnapshot(vision),

            Agent2Triage = ToSnapshot(triage),

            Agent3Estimator = ToSnapshot(estimator),

            Agent4Coordinator = ToSnapshot(coordinator),

            LatestHumanReviewId =
                humanReview?.Id,

            LatestHumanDecision =
                humanDecision,

            LatestEstimateId =
                estimate?.Id,

            BlockingReasons =
                eligibility.BlockingReasons,

            CheckedAtUtc = DateTime.UtcNow
        };
    }

    // ========================================
    // CONVERT AI RUN TO SAFE SUMMARY
    // ========================================

    private static WorkflowAgentSnapshot?
        ToSnapshot(AiAgentRun? run)
    {
        if (run == null)
        {
            return null;
        }

        return new WorkflowAgentSnapshot
        {
            Id = run.Id,
            Status = run.Status.ToString(),
            CreatedAtUtc = run.CreatedAtUtc
        };
    }
}
