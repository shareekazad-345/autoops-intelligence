
using AutoOps.Api.Data;
using AutoOps.Api.Models;

using Microsoft.EntityFrameworkCore;

namespace AutoOps.Api.Services;

// ============================================
// AUTOOPS — MULTI-AGENT WORKFLOW ORCHESTRATOR
// ============================================

// ========================================
// 1. AGENT EXECUTION SUMMARY
// ========================================

public sealed class WorkflowAgentSnapshot
{
    public Guid Id { get; init; }

    public string Status { get; init; } = "";

    public DateTime CreatedAtUtc { get; init; }

    public DateTime? CompletedAtUtc { get; init; }
}


// ========================================
// 2. COMPLETE WORKFLOW STATUS
// ========================================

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

    public bool CanScheduleRepair { get; init; }

    public WorkflowAgentSnapshot? Agent1Vision
        { get; init; }

    public WorkflowAgentSnapshot? Agent2Triage
        { get; init; }

    public WorkflowAgentSnapshot? Agent3Estimator
        { get; init; }

    public WorkflowAgentSnapshot? Agent4Coordinator
        { get; init; }

    public Guid? LatestHumanReviewId { get; init; }

    public string? LatestHumanDecision { get; init; }

    public Guid? LatestEstimateId { get; init; }

    public IReadOnlyList<string> BlockingReasons
        { get; init; } = Array.Empty<string>();

    public DateTime CheckedAtUtc { get; init; }
}


// ========================================
// 3. WORKFLOW ORCHESTRATOR SERVICE
// ========================================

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
    // 4. GET CURRENT WORKFLOW STATUS
    // ========================================

    public async Task<AutoOpsWorkflowSnapshot?>
        GetStatusAsync(
            Guid inspectionId,
            CancellationToken cancellationToken = default)
    {
        // ------------------------------------
        // STEP 1 — LOAD INSPECTION
        // ------------------------------------

        var inspection =
            await _db.InspectionReports
                .AsNoTracking()
                .Include(x => x.Vehicle)
                .FirstOrDefaultAsync(
                    x => x.Id == inspectionId,
                    cancellationToken);

        if (inspection == null)
        {
            return null;
        }


        // ------------------------------------
        // STEP 2 — SHARED ELIGIBILITY CHECK
        // ------------------------------------

        // This uses the existing backend
        // rules instead of duplicating them.

        var eligibility =
            await _eligibility.CheckAsync(
                inspectionId,
                cancellationToken);

        if (eligibility == null)
        {
            return null;
        }


        // ------------------------------------
        // STEP 3 — LOAD PHOTOGRAPH INFORMATION
        // ------------------------------------

        var photographs =
            await _db.InspectionImages
                .AsNoTracking()
                .Where(x =>
                    x.InspectionReportId == inspectionId)
                .Select(x => new
                {
                    x.Id,
                    x.UploadedAtUtc
                })
                .ToListAsync(cancellationToken);


        // ------------------------------------
        // STEP 4 — LOAD AGENT 1
        // ------------------------------------

        var vision = await GetLatestAgentRunAsync(
            inspectionId,
            AiAgentType.DamageVision,
            cancellationToken);


        // ------------------------------------
        // STEP 5 — LOAD AGENT 2
        // ------------------------------------

        var triage = await GetLatestAgentRunAsync(
            inspectionId,
            AiAgentType.DamageTriage,
            cancellationToken);


        // ------------------------------------
        // STEP 6 — LOAD AGENT 3
        // ------------------------------------

        var estimator = await GetLatestAgentRunAsync(
            inspectionId,
            AiAgentType.RepairEstimator,
            cancellationToken);


        // ------------------------------------
        // STEP 7 — LOAD AGENT 4
        // ------------------------------------

        // Agent 4 is not implemented yet.
        // We still inspect its future run type.

        var coordinator = await GetLatestAgentRunAsync(
            inspectionId,
            AiAgentType.WorkshopCoordinator,
            cancellationToken);


        // ------------------------------------
        // STEP 8 — LOAD HUMAN REVIEW
        // ------------------------------------

        var humanReview =
            await _db.InspectionHumanReviews
                .AsNoTracking()
                .Where(x =>
                    x.InspectionReportId == inspectionId)
                .OrderByDescending(x => x.CreatedAtUtc)
                .ThenByDescending(x => x.Id)
                .FirstOrDefaultAsync(
                    cancellationToken);


        // ------------------------------------
        // STEP 9 — LOAD ACTIVE REPAIR ESTIMATE
        // ------------------------------------

        var estimate =
            await _db.RepairEstimates
                .AsNoTracking()
                .Where(x =>
                    x.InspectionReportId == inspectionId &&
                    x.Status != RepairEstimateStatus.Cancelled)
                .OrderByDescending(x => x.CreatedAtUtc)
                .ThenByDescending(x => x.Id)
                .FirstOrDefaultAsync(
                    cancellationToken);


        // ------------------------------------
        // STEP 10 — CHECK VISION EVIDENCE
        // ------------------------------------

        var visionEvidenceCurrent = false;

        if (vision != null &&
            vision.Status == AiRunStatus.Completed &&
            vision.CompletedAtUtc.HasValue)
        {
            var analyzedPhotoIds =
                await _db.AiAgentRunEvidences
                    .AsNoTracking()
                    .Where(x =>
                        x.AiAgentRunId == vision.Id)
                    .Select(x => x.InspectionImageId)
                    .ToListAsync(
                        cancellationToken);

            var analyzedSet =
                analyzedPhotoIds.ToHashSet();

            visionEvidenceCurrent =
                photographs.Count > 0 &&
                analyzedSet.Count > 0 &&
                photographs.All(photo =>
                    analyzedSet.Contains(photo.Id) &&
                    photo.UploadedAtUtc <=
                        vision.CreatedAtUtc);
        }


        // ====================================
        // 5. DETERMINE CURRENT WORKFLOW STAGE
        // ====================================

        string currentStage;
        string nextAction;

        var humanDecision =
            humanReview?.Decision.ToString();


        // ------------------------------------
        // NO PHOTOGRAPHS
        // ------------------------------------

        if (photographs.Count == 0)
        {
            currentStage = "AwaitingEvidence";

            nextAction =
                "Upload inspection photographs before running Agent 1.";
        }


        // ------------------------------------
        // AGENT 1 HAS NOT RUN
        // ------------------------------------

        else if (vision == null)
        {
            currentStage = "AwaitingVision";

            nextAction =
                "Run Agent 1 to analyze the inspection photographs.";
        }


        // ------------------------------------
        // AGENT 1 IS PROCESSING
        // ------------------------------------

        else if (
            vision.Status == AiRunStatus.Running ||
            vision.Status == AiRunStatus.Queued)
        {
            currentStage = "VisionInProgress";

            nextAction =
                "Check the current Damage Vision execution.";
        }


        // ------------------------------------
        // AGENT 1 NEEDS MORE EVIDENCE
        // ------------------------------------

        else if (
            vision.Status == AiRunStatus.NeedsMoreEvidence)
        {
            currentStage = "AwaitingEvidence";

            nextAction =
                "Upload the additional photographs requested by Agent 1.";
        }


        // ------------------------------------
        // VISION FAILED OR EVIDENCE CHANGED
        // ------------------------------------

        else if (
            vision.Status != AiRunStatus.Completed ||
            !vision.CompletedAtUtc.HasValue ||
            !visionEvidenceCurrent)
        {
            currentStage = "AwaitingVision";

            nextAction =
                "Run Agent 1 again using the current inspection evidence.";
        }


        // ------------------------------------
        // AGENT 2 HAS NOT RUN
        // ------------------------------------

        else if (triage == null)
        {
            currentStage = "AwaitingTriage";

            nextAction =
                "Run Agent 2 using the latest Vision assessment.";
        }


        // ------------------------------------
        // AGENT 2 IS PROCESSING
        // ------------------------------------

        else if (
            triage.Status == AiRunStatus.Running ||
            triage.Status == AiRunStatus.Queued)
        {
            currentStage = "TriageInProgress";

            nextAction =
                "Check the current Damage Triage execution.";
        }


        // ------------------------------------
        // AGENT 2 NEEDS MORE EVIDENCE
        // ------------------------------------

        else if (
            triage.Status == AiRunStatus.NeedsMoreEvidence)
        {
            currentStage = "AwaitingEvidence";

            nextAction =
                "Resolve the evidence and identity concerns identified by Agent 2.";
        }


        // ------------------------------------
        // TRIAGE FAILED OR IS OUTDATED
        // ------------------------------------

        else if (
            triage.Status != AiRunStatus.Completed ||
            !triage.CompletedAtUtc.HasValue ||
            triage.CreatedAtUtc <
                vision.CompletedAtUtc.Value)
        {
            currentStage = "AwaitingTriage";

            nextAction =
                "Run Agent 2 again using the latest Vision result.";
        }


        // ------------------------------------
        // HUMAN REQUESTED MORE EVIDENCE
        // ------------------------------------

        else if (string.Equals(
            humanDecision,
            "RequestMoreEvidence",
            StringComparison.OrdinalIgnoreCase))
        {
            currentStage = "AwaitingEvidence";

            nextAction =
                "Provide the evidence requested by the reviewer, then repeat the AI assessments.";
        }


        // ------------------------------------
        // HUMAN REJECTED INSPECTION
        // ------------------------------------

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
            currentStage = "Rejected";

            nextAction =
                "The inspection was rejected. Follow the authorized review process.";
        }


        // ------------------------------------
        // AWAITING HUMAN APPROVAL
        // ------------------------------------

        else if (
            humanReview == null ||
            humanReview.Decision !=
                HumanReviewDecision.Approve)
        {
            currentStage = "AwaitingHumanReview";

            nextAction =
                "An authorized reviewer must approve the current AI assessments.";
        }


        // ------------------------------------
        // AN ESTIMATE ALREADY EXISTS
        // ------------------------------------

        else if (
            estimate != null &&
            eligibility.BlockingReasons.Count == 1 &&
            eligibility.BlockingReasons[0] ==
                "An active repair estimate already exists for this inspection.")
        {
            currentStage =
                "AwaitingTechnicianConfirmation";

            nextAction =
                "Review the saved estimate and obtain technician confirmation before workshop scheduling.";
        }


        // ------------------------------------
        // OTHER ELIGIBILITY BLOCKERS
        // ------------------------------------

        else if (!eligibility.CanCreateEstimate)
        {
            currentStage = "PausedForReview";

            nextAction =
                "Resolve all outstanding eligibility blockers before repair estimation.";
        }


        // ------------------------------------
        // AGENT 3 IS CURRENTLY RUNNING
        // ------------------------------------

        else if (
            estimator?.Status == AiRunStatus.Running ||
            estimator?.Status == AiRunStatus.Queued)
        {
            currentStage = "EstimationInProgress";

            nextAction =
                "Check the current Agent 3 execution.";
        }


        // ------------------------------------
        // AGENT 3 HAS GENERATED SUGGESTIONS
        // ------------------------------------

        else if (
            estimator?.Status == AiRunStatus.Completed)
        {
            currentStage =
                "AwaitingTechnicianConfirmation";

            nextAction =
                "A qualified technician must review the recommended repair operations.";
        }


        // ------------------------------------
        // READY FOR AGENT 3
        // ------------------------------------

        else
        {
            currentStage = "ReadyForEstimation";

            nextAction =
                "Check verified catalog prices and run Agent 3 for repair recommendations.";
        }


        // ====================================
        // 6. RETURN WORKFLOW SNAPSHOT
        // ====================================

        return new AutoOpsWorkflowSnapshot
        {
            InspectionId = inspectionId,

            RegistrationNumber =
                inspection.Vehicle.RegistrationNumber,

            InspectionStatus =
                inspection.Status.ToString(),

            PhotographCount =
                photographs.Count,

            CurrentStage =
                currentStage,

            NextAction =
                nextAction,

            CanCreateEstimate =
                eligibility.CanCreateEstimate,

            // Advisory status only.
            // The Agent 3 controller performs
            // final eligibility and price checks.

            CanRunAgent3 =
                eligibility.CanCreateEstimate &&
                currentStage == "ReadyForEstimation",

            // Agent 4 scheduling is not yet
            // implemented or authorized.

            CanScheduleRepair = false,

            Agent1Vision =
                ToSnapshot(vision),

            Agent2Triage =
                ToSnapshot(triage),

            Agent3Estimator =
                ToSnapshot(estimator),

            Agent4Coordinator =
                ToSnapshot(coordinator),

            LatestHumanReviewId =
                humanReview?.Id,

            LatestHumanDecision =
                humanDecision,

            LatestEstimateId =
                estimate?.Id,

            BlockingReasons =
                eligibility.BlockingReasons,

            CheckedAtUtc =
                DateTime.UtcNow
        };
    }


    // ========================================
    // 7. LOAD MOST RECENT AGENT EXECUTION
    // ========================================

    private async Task<AiAgentRun?>
        GetLatestAgentRunAsync(
            Guid inspectionId,
            AiAgentType agentType,
            CancellationToken cancellationToken)
    {
        return await _db.AiAgentRuns
            .AsNoTracking()
            .Where(run =>
                run.InspectionReportId == inspectionId &&
                run.AgentType == agentType)
            .OrderByDescending(run =>
                run.CreatedAtUtc)
            .ThenByDescending(run =>
                run.Id)
            .FirstOrDefaultAsync(
                cancellationToken);
    }


    // ========================================
    // 8. CONVERT RUN INTO SAFE STATUS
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

            CreatedAtUtc = run.CreatedAtUtc,

            CompletedAtUtc = run.CompletedAtUtc
        };
    }
}
