
using System.Collections.Concurrent;

using AutoOps.Api.Data;
using AutoOps.Api.Models;

using Microsoft.EntityFrameworkCore;

namespace AutoOps.Api.Services;

// ============================================
// INITIAL MULTI-AGENT WORKFLOW RESULT
// ============================================

public sealed class InitialWorkflowResult
{
    public int HttpStatusCode { get; init; }

    public string Outcome { get; init; } = "";

    public string Message { get; init; } = "";

    public Guid InspectionId { get; init; }

    public Guid? VisionRunId { get; init; }

    public Guid? TriageRunId { get; init; }

    public string? VisionStatus { get; init; }

    public string? TriageStatus { get; init; }

    public bool HumanReviewRequired { get; init; }
}

// ============================================
// AGENT 1 → AGENT 2 COORDINATION
// ============================================

public sealed class InitialInspectionWorkflowService
{
    private readonly AutoOpsDbContext _db;

    private readonly DamageVisionExecutionService
        _vision;

    private readonly DamageTriageExecutionService
        _triage;

    // Development safeguard against two
    // orchestration requests in one API process.
    //
    // This is NOT a distributed database lock.
    // Production deployment needs durable
    // concurrency controls.

    private static readonly
        ConcurrentDictionary<Guid, SemaphoreSlim>
        InspectionLocks = new();

    public InitialInspectionWorkflowService(
        AutoOpsDbContext db,
        DamageVisionExecutionService vision,
        DamageTriageExecutionService triage)
    {
        _db = db;
        _vision = vision;
        _triage = triage;
    }

    // ========================================
    // RUN INITIAL INSPECTION WORKFLOW
    // ========================================

    public async Task<InitialWorkflowResult> RunAsync(
        Guid inspectionId,
        Guid requestedByUserId,
        CancellationToken cancellationToken = default)
    {
        if (requestedByUserId == Guid.Empty)
        {
            return Result(
                inspectionId,
                401,
                "Unauthorized",
                "An authenticated user is required.");
        }

        var gate = InspectionLocks.GetOrAdd(
            inspectionId,
            _ => new SemaphoreSlim(1, 1));

        // Do not queue a second orchestration
        // request for the same inspection.

        if (!await gate.WaitAsync(
            0, cancellationToken))
        {
            return Result(
                inspectionId,
                409,
                "AlreadyRunning",
                "An initial workflow execution is already in progress.");
        }

        try
        {
            return await ExecuteAsync(
                inspectionId,
                requestedByUserId,
                cancellationToken);
        }
        finally
        {
            gate.Release();
        }
    }

    // ========================================
    // PRIVATE WORKFLOW IMPLEMENTATION
    // ========================================

    private async Task<InitialWorkflowResult>
        ExecuteAsync(
            Guid inspectionId,
            Guid requestedByUserId,
            CancellationToken cancellationToken)
    {
        // ------------------------------------
        // 1. LOAD THE INSPECTION
        // ------------------------------------

        var inspection = await _db.InspectionReports
            .AsNoTracking()
            .FirstOrDefaultAsync(
                x => x.Id == inspectionId,
                cancellationToken);

        if (inspection == null)
        {
            return Result(
                inspectionId,
                404,
                "NotFound",
                "Inspection not found.");
        }

        // Never restart an already approved
        // or rejected inspection automatically.

        var inspectionStatus =
            inspection.Status.ToString();

        if (inspectionStatus == "Approved" ||
            inspectionStatus == "Rejected")
        {
            return Result(
                inspectionId,
                409,
                "ApprovalGate",
                "This inspection already has a final decision. Use the authorized review process before reanalysis.");
        }

        // ------------------------------------
        // 2. CHECK PHOTOGRAPHS
        // ------------------------------------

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
            return Result(
                inspectionId,
                409,
                "AwaitingEvidence",
                "Upload inspection photographs before running Agent 1.");
        }

        if (photographs.Count > 3)
        {
            return Result(
                inspectionId,
                409,
                "EvidenceLimit",
                "The current Vision execution service supports a maximum of three photographs. Review the evidence handling before running this inspection.");
        }

        // ------------------------------------
        // 3. CHECK THE LATEST HUMAN DECISION
        // ------------------------------------

        var humanReview =
            await _db.InspectionHumanReviews
                .AsNoTracking()
                .Where(x =>
                    x.InspectionReportId == inspectionId)
                .OrderByDescending(x => x.CreatedAtUtc)
                .ThenByDescending(x => x.Id)
                .FirstOrDefaultAsync(cancellationToken);

        var humanDecision =
            humanReview?.Decision.ToString();

        if (humanDecision == "Approve" ||
            humanDecision == "Approved" ||
            humanDecision == "Reject" ||
            humanDecision == "Rejected")
        {
            return Result(
                inspectionId,
                409,
                "ApprovalGate",
                "A human decision already exists. This workflow cannot override it.");
        }

        // If a reviewer requested more evidence,
        // require photographs uploaded after
        // that review before attempting again.

        if (humanReview != null &&
            humanDecision == "RequestMoreEvidence" &&
            !photographs.Any(x =>
                x.UploadedAtUtc >
                humanReview.CreatedAtUtc))
        {
            return Result(
                inspectionId,
                409,
                "AwaitingEvidence",
                "The reviewer requested more evidence. Upload new photographs before restarting analysis.");
        }

        // ------------------------------------
        // 4. CHECK OTHER ACTIVE AI EXECUTIONS
        // ------------------------------------

        var activeRun = await _db.AiAgentRuns
            .AsNoTracking()
            .AnyAsync(x =>
                x.InspectionReportId == inspectionId &&
                (
                    x.Status == AiRunStatus.Queued ||
                    x.Status == AiRunStatus.Running
                ),
                cancellationToken);

        if (activeRun)
        {
            return Result(
                inspectionId,
                409,
                "AlreadyRunning",
                "Another AI execution is queued or running for this inspection.");
        }

        // ------------------------------------
        // 5. FIND THE LATEST VISION RUN
        // ------------------------------------

        var latestVision = await _db.AiAgentRuns
            .AsNoTracking()
            .Where(x =>
                x.InspectionReportId == inspectionId &&
                x.AgentType == AiAgentType.DamageVision)
            .OrderByDescending(x => x.CreatedAtUtc)
            .ThenByDescending(x => x.Id)
            .FirstOrDefaultAsync(cancellationToken);

        var visionIsCurrent =
            latestVision != null &&
            latestVision.Status == AiRunStatus.Completed &&
            !string.IsNullOrWhiteSpace(
                latestVision.ResultJson) &&
            await VisionCoversCurrentPhotosAsync(
                inspectionId,
                latestVision,
                cancellationToken);

        Guid? visionRunId = null;

        // ------------------------------------
        // 6. CHECK EXISTING TRIAGE RESULTS
        // ------------------------------------

        // If an unchanged evidence set has
        // already been assessed, avoid calling
        // Gemini again unnecessarily.

        if (visionIsCurrent && latestVision != null)
        {
            var latestTriage =
                await _db.AiAgentRuns
                    .AsNoTracking()
                    .Where(x =>
                        x.InspectionReportId == inspectionId &&
                        x.AgentType ==
                            AiAgentType.DamageTriage)
                    .OrderByDescending(x => x.CreatedAtUtc)
                    .ThenByDescending(x => x.Id)
                    .FirstOrDefaultAsync(cancellationToken);

            if (latestTriage != null &&
                latestVision.CompletedAtUtc.HasValue &&
                latestTriage.CreatedAtUtc >=
                    latestVision.CompletedAtUtc.Value &&
                (
                    latestTriage.Status ==
                        AiRunStatus.Completed ||
                    latestTriage.Status ==
                        AiRunStatus.NeedsMoreEvidence
                ))
            {
                return new InitialWorkflowResult
                {
                    HttpStatusCode = 409,

                    InspectionId = inspectionId,

                    Outcome = "AlreadyAnalyzed",

                    VisionRunId = latestVision.Id,

                    TriageRunId = latestTriage.Id,

                    VisionStatus =
                        latestVision.Status.ToString(),

                    TriageStatus =
                        latestTriage.Status.ToString(),

                    Message =
                        "The current photographs have already been assessed. Review the existing results and human decision instead of repeating the AI calls."
                };
            }

            // Reuse valid Vision evidence
            // when only Agent 2 needs to run.

            visionRunId = latestVision.Id;
        }
        else
        {
            // --------------------------------
            // 7. RUN AGENT 1 — DAMAGE VISION
            // --------------------------------

            var visionResult = await _vision.RunAsync(
                inspectionId,
                requestedByUserId,
                cancellationToken);

            if (!visionResult.Succeeded)
            {
                return new InitialWorkflowResult
                {
                    HttpStatusCode =
                        visionResult.HttpStatusCode,

                    InspectionId = inspectionId,

                    Outcome = "VisionFailed",

                    VisionRunId = visionResult.RunId,

                    VisionStatus =
                        visionResult.Status?.ToString(),

                    Message =
                        visionResult.Message ??
                        "Damage Vision could not complete."
                };
            }

            visionRunId = visionResult.RunId;

            // If Agent 1 itself requests more
            // evidence, stop here.
            //
            // Never automatically advance
            // to repair estimation.

            if (visionResult.Status ==
                AiRunStatus.NeedsMoreEvidence)
            {
                return new InitialWorkflowResult
                {
                    HttpStatusCode = 200,

                    InspectionId = inspectionId,

                    Outcome = "AwaitingEvidence",

                    VisionRunId = visionRunId,

                    VisionStatus =
                        AiRunStatus.NeedsMoreEvidence
                            .ToString(),

                    Message =
                        "Agent 1 requested additional evidence. Agent 2 was not started."
                };
            }

            if (visionResult.Status !=
                AiRunStatus.Completed)
            {
                return Result(
                    inspectionId,
                    409,
                    "VisionIncomplete",
                    "Agent 1 did not produce a completed assessment.");
            }
        }

        // ------------------------------------
        // 8. RECHECK VISION SOURCE FRESHNESS
        // ------------------------------------

        // The photograph collection could
        // change during the Gemini request.
        // Verify before passing results
        // to Agent 2.

        var sourceVision = await _db.AiAgentRuns
            .AsNoTracking()
            .FirstOrDefaultAsync(
                x => x.Id == visionRunId &&
                     x.InspectionReportId == inspectionId &&
                     x.AgentType == AiAgentType.DamageVision,
                cancellationToken);

        if (sourceVision == null ||
            sourceVision.Status !=
                AiRunStatus.Completed ||
            !await VisionCoversCurrentPhotosAsync(
                inspectionId,
                sourceVision,
                cancellationToken))
        {
            return new InitialWorkflowResult
            {
                HttpStatusCode = 409,

                InspectionId = inspectionId,

                Outcome = "EvidenceChanged",

                VisionRunId = visionRunId,

                Message =
                    "Inspection evidence changed or the Vision result is no longer valid. Repeat Agent 1 before Agent 2."
            };
        }

        // ------------------------------------
        // 9. RUN AGENT 2 — DAMAGE TRIAGE
        // ------------------------------------

        var triageResult = await _triage.RunAsync(
            inspectionId,
            requestedByUserId,
            cancellationToken);

        if (!triageResult.Succeeded)
        {
            return new InitialWorkflowResult
            {
                HttpStatusCode =
                    triageResult.HttpStatusCode,

                InspectionId = inspectionId,

                Outcome = "TriageFailed",

                VisionRunId = visionRunId,

                TriageRunId = triageResult.RunId,

                VisionStatus = "Completed",

                TriageStatus =
                    triageResult.Status?.ToString(),

                Message =
                    triageResult.Message ??
                    "Damage Triage could not complete."
            };
        }

        // ------------------------------------
        // 10. STOP AT THE APPROPRIATE GATE
        // ------------------------------------

        if (triageResult.Status ==
            AiRunStatus.NeedsMoreEvidence)
        {
            return new InitialWorkflowResult
            {
                HttpStatusCode = 200,

                InspectionId = inspectionId,

                Outcome = "AwaitingEvidence",

                VisionRunId = visionRunId,

                TriageRunId = triageResult.RunId,

                VisionStatus = "Completed",

                TriageStatus = "NeedsMoreEvidence",

                HumanReviewRequired = true,

                Message =
                    "Agent 2 identified unresolved evidence or risk concerns. Authorized human review and additional evidence are required. Agent 3 was not started."
            };
        }

        if (triageResult.Status !=
            AiRunStatus.Completed)
        {
            return Result(
                inspectionId,
                409,
                "TriageIncomplete",
                "Agent 2 did not return a completed assessment.");
        }

        // ------------------------------------
        // 11. HUMAN APPROVAL IS MANDATORY
        // ------------------------------------

        return new InitialWorkflowResult
        {
            HttpStatusCode = 200,

            InspectionId = inspectionId,

            Outcome = "AwaitingHumanReview",

            VisionRunId = visionRunId,

            TriageRunId = triageResult.RunId,

            VisionStatus = "Completed",

            TriageStatus = "Completed",

            HumanReviewRequired = true,

            Message =
                "Agent 1 and Agent 2 completed. An authorized human reviewer must assess the current evidence before repair estimation can proceed."
        };
    }

    // ========================================
    // CHECK VISION PHOTO COVERAGE
    // ========================================

    private async Task<bool>
        VisionCoversCurrentPhotosAsync(
            Guid inspectionId,
            AiAgentRun visionRun,
            CancellationToken cancellationToken)
    {
        if (!visionRun.CompletedAtUtc.HasValue ||
            visionRun.Status != AiRunStatus.Completed)
        {
            return false;
        }

        var photos = await _db.InspectionImages
            .AsNoTracking()
            .Where(x =>
                x.InspectionReportId == inspectionId)
            .Select(x => new
            {
                x.Id,
                x.UploadedAtUtc
            })
            .ToListAsync(cancellationToken);

        var linkedIds = await _db.AiAgentRunEvidences
            .AsNoTracking()
            .Where(x =>
                x.AiAgentRunId == visionRun.Id)
            .Select(x => x.InspectionImageId)
            .ToListAsync(cancellationToken);

        if (photos.Count == 0 ||
            photos.Count > 3 ||
            photos.Count != linkedIds.Count)
        {
            return false;
        }

        var linkedSet = linkedIds.ToHashSet();

        return photos.All(x =>
            linkedSet.Contains(x.Id) &&
            x.UploadedAtUtc <=
                visionRun.CreatedAtUtc);
    }

    // ========================================
    // REJECTION RESULT HELPER
    // ========================================

    private static InitialWorkflowResult Result(
        Guid inspectionId,
        int statusCode,
        string outcome,
        string message)
    {
        return new InitialWorkflowResult
        {
            HttpStatusCode = statusCode,

            InspectionId = inspectionId,

            Outcome = outcome,

            Message = message
        };
    }
}
