
using System.Security.Claims;
using System.Text.Json;

using AutoOps.Api.Data;
using AutoOps.Api.Models;
using AutoOps.Api.Services;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AutoOps.Api.Controllers;

// ============================================
// AGENT 3 — REAL INSPECTION CONTROLLER
// ============================================

[ApiController]
[Route("api/inspections/{inspectionId:guid}/ai/estimator")]
[Authorize(
    Roles = "Administrator,ServiceManager,ServiceAdvisor")]
public sealed class RepairEstimatorInspectionController
    : ControllerBase
{
    private readonly AutoOpsDbContext _db;
    private readonly RepairEstimateEligibilityService _eligibility;
    private readonly RepairEstimatorAiService _agent;
    private readonly ILogger<RepairEstimatorInspectionController>
        _logger;

    public RepairEstimatorInspectionController(
        AutoOpsDbContext db,
        RepairEstimateEligibilityService eligibility,
        RepairEstimatorAiService agent,
        ILogger<RepairEstimatorInspectionController> logger)
    {
        _db = db;
        _eligibility = eligibility;
        _agent = agent;
        _logger = logger;
    }

    // ========================================
    // POST — RUN AGENT 3
    // ========================================

    [HttpPost("run")]
    public async Task<IActionResult> Run(
        Guid inspectionId,
        CancellationToken cancellationToken)
    {
        // ====================================
        // 1. IDENTIFY AUTHENTICATED USER
        // ====================================

        var rawUserId =
            User.FindFirstValue(ClaimTypes.NameIdentifier);

        if (!Guid.TryParse(rawUserId, out var userId))
        {
            return Unauthorized(new
            {
                message = "A valid staff session is required."
            });
        }

        // ====================================
        // 2. CHECK ELIGIBILITY BEFORE GEMINI
        // ====================================

        var eligibility = await _eligibility.CheckAsync(
            inspectionId,
            cancellationToken);

        if (eligibility == null)
        {
            return NotFound(new
            {
                message = "Inspection not found."
            });
        }

        if (!eligibility.CanCreateEstimate)
        {
            return Conflict(new
            {
                message =
                    "Agent 3 cannot run because this inspection is not eligible for repair estimation.",

                inspectionId,

                canRunEstimator = false,

                blockingReasons = eligibility.BlockingReasons
            });
        }

        if (!eligibility.SourceVisionRunId.HasValue ||
            !eligibility.SourceTriageRunId.HasValue ||
            !eligibility.LatestHumanReviewId.HasValue)
        {
            return Conflict(new
            {
                message =
                    "Current AI evidence or human approval is missing."
            });
        }

        // ====================================
        // 3. LOAD ACTUAL INSPECTION
        // ====================================

        var inspection = await _db.InspectionReports
            .AsNoTracking()
            .Include(x => x.Vehicle)
            .FirstOrDefaultAsync(
                x => x.Id == inspectionId,
                cancellationToken);

        if (inspection == null)
        {
            return NotFound(new
            {
                message = "Inspection not found."
            });
        }

        // ====================================
        // 4. LOAD SAVED AGENT 1 AND 2 RESULTS
        // ====================================

        var visionRun = await _db.AiAgentRuns
            .AsNoTracking()
            .FirstOrDefaultAsync(
                x =>
                    x.Id ==
                        eligibility.SourceVisionRunId.Value &&
                    x.InspectionReportId == inspectionId &&
                    x.AgentType == AiAgentType.DamageVision,
                cancellationToken);

        var triageRun = await _db.AiAgentRuns
            .AsNoTracking()
            .FirstOrDefaultAsync(
                x =>
                    x.Id ==
                        eligibility.SourceTriageRunId.Value &&
                    x.InspectionReportId == inspectionId &&
                    x.AgentType == AiAgentType.DamageTriage,
                cancellationToken);

        if (visionRun == null || triageRun == null)
        {
            return Conflict(new
            {
                message = "Saved AI assessments are missing."
            });
        }

        // Extract relevant structured findings.
        // Do not send raw JSON histories or
        // customer contact details to Gemini.

        var visionFindings = ExtractHighlights(
            visionRun.ResultJson,
            "assessment");

        var triageFindings = ExtractHighlights(
            triageRun.ResultJson,
            "triage");

        if (string.IsNullOrWhiteSpace(visionFindings) ||
            string.IsNullOrWhiteSpace(triageFindings))
        {
            return Conflict(new
            {
                message =
                    "The saved Vision or Triage result does not contain usable findings."
            });
        }

        // ====================================
        // 5. LOAD VERIFIED CATALOG ITEMS
        // ====================================

        var candidates = await _db.RepairCatalogItems
            .AsNoTracking()
            .Where(x =>
                x.IsActive &&
                x.UnitPrice > 0 &&
                x.PriceVerifiedAtUtc != null &&
                x.PriceSource != null)
            .OrderBy(x => x.Code)
            .Take(100)
            .ToListAsync(cancellationToken);

        var verifiedItems = new List<RepairCatalogItem>();

        foreach (var item in candidates)
        {
            var source = item.PriceSource?.Trim() ?? "";

            // Never include demonstration catalog prices.

            var isDemo =
                item.Code.StartsWith(
                    "DEMO-",
                    StringComparison.OrdinalIgnoreCase) ||
                source.StartsWith(
                    "DEMO",
                    StringComparison.OrdinalIgnoreCase) ||
                source.Equals(
                    "Development test data",
                    StringComparison.OrdinalIgnoreCase);

            if (isDemo)
            {
                continue;
            }

            // The last audit action must be Verified.

            var latestAudit =
                await _db.RepairPriceVerificationRecords
                    .AsNoTracking()
                    .Where(x =>
                        x.RepairCatalogItemId == item.Id)
                    .OrderByDescending(x => x.CreatedAtUtc)
                    .ThenByDescending(x => x.Id)
                    .FirstOrDefaultAsync(cancellationToken);

            if (latestAudit == null ||
                latestAudit.Action !=
                    RepairPriceVerificationAction.Verified)
            {
                continue;
            }

            // Verify the current price matches
            // the audited price snapshot.

            var auditMatches =
                item.PriceVerifiedAtUtc.HasValue &&
                item.PriceVerifiedAtUtc.Value ==
                    latestAudit.CreatedAtUtc &&
                item.UnitPrice ==
                    latestAudit.UnitPriceSnapshot &&
                item.CurrencyCode ==
                    latestAudit.CurrencyCodeSnapshot &&
                string.Equals(
                    source,
                    latestAudit.PriceSourceSnapshot?.Trim(),
                    StringComparison.Ordinal);

            if (!auditMatches)
            {
                continue;
            }

            verifiedItems.Add(item);

            // Keep Gemini's catalog bounded.

            if (verifiedItems.Count == 40)
            {
                break;
            }
        }

        if (verifiedItems.Count == 0)
        {
            return Conflict(new
            {
                message =
                    "No genuine, verified catalog items are available. Verify actual workshop prices before running Agent 3."
            });
        }

        // ====================================
        // 6. PREPARE EVIDENCE FOR GEMINI
        // ====================================

        // Vehicle registration and customer
        // identifiers are intentionally omitted.
        //
        // Original photograph files are not
        // transmitted by this controller.
        // Gemini receives saved AI findings.

        var scenario = $"""
            REAL AUTOOPS REPAIR INSPECTION

            This inspection passed the initial
            server-side estimation eligibility check.

            Vehicle make:
            {inspection.Vehicle.Make}

            Vehicle model:
            {inspection.Vehicle.Model}

            Vehicle year:
            {inspection.Vehicle.Year}

            Reported damage area:
            {inspection.DamageArea}

            AGENT 1 — SAVED VISION FINDINGS:
            {visionFindings}

            AGENT 2 — SAVED TRIAGE FINDINGS:
            {triageFindings}

            An authorized human review exists
            for the current AI assessments.

            Recommend only catalog items that
            are supported by these findings.

            Do not invent hidden damage.
            Do not invent prices or labor hours.
            Do not authorize repairs.
            Do not declare the vehicle safe.

            All recommendations require
            confirmation by a qualified technician.
            """;

        // ====================================
        // 7. LINK EXISTING PHOTO EVIDENCE
        // ====================================

        var photoIds = await _db.AiAgentRunEvidences
            .AsNoTracking()
            .Where(x =>
                x.AiAgentRunId == visionRun.Id)
            .Select(x => x.InspectionImageId)
            .ToListAsync(cancellationToken);

        if (photoIds.Count == 0)
        {
            return Conflict(new
            {
                message =
                    "The Vision assessment has no linked photograph evidence."
            });
        }

        // ====================================
        // 8. CREATE AI RUN HISTORY
        // ====================================

        var now = DateTime.UtcNow;

        var run = new AiAgentRun
        {
            Id = Guid.NewGuid(),

            InspectionReportId = inspectionId,

            RequestedByUserId = userId,

            AgentType = AiAgentType.RepairEstimator,

            Status = AiRunStatus.Running,

            Provider = "Google Gemini",

            ModelName = _agent.ModelName,

            PromptVersion = "repair-inspection-v1",

            CreatedAtUtc = now,

            StartedAtUtc = now
        };

        foreach (var photoId in photoIds)
        {
            run.EvidenceImages.Add(
                new AiAgentRunEvidence
                {
                    AiAgentRunId = run.Id,

                    InspectionImageId = photoId,

                    LinkedAtUtc = now
                });
        }

        _db.AiAgentRuns.Add(run);

        await _db.SaveChangesAsync(cancellationToken);

        // ====================================
        // 9. CALL GEMINI REPAIR AGENT
        // ====================================

        try
        {
            var recommendation =
                await _agent.RecommendAsync(
                    scenario,
                    verifiedItems,
                    cancellationToken);

            // =================================
            // 10. RECHECK APPROVAL AFTER GEMINI
            // =================================

            // A human review or inspection
            // could change during the API call.

            var currentEligibility =
                await _eligibility.CheckAsync(
                    inspectionId,
                    cancellationToken);

            var stillEligible =
                currentEligibility != null &&
                currentEligibility.CanCreateEstimate &&
                currentEligibility.SourceVisionRunId ==
                    eligibility.SourceVisionRunId &&
                currentEligibility.SourceTriageRunId ==
                    eligibility.SourceTriageRunId &&
                currentEligibility.LatestHumanReviewId ==
                    eligibility.LatestHumanReviewId;

            if (!stillEligible)
            {
                run.Status = AiRunStatus.NeedsMoreEvidence;

                run.ErrorSummary =
                    "Inspection approval or evidence changed during analysis.";

                run.CompletedAtUtc = DateTime.UtcNow;

                await _db.SaveChangesAsync(
                    cancellationToken);

                return Conflict(new
                {
                    runId = run.Id,

                    canRunEstimator = false,

                    message =
                        "Inspection eligibility changed during Gemini analysis. Recommendations were not accepted."
                });
            }

            // =================================
            // 11. RESOLVE ALLOWED CATALOG CODES
            // =================================

            var suggestedItems = verifiedItems
                .Where(item =>
                    recommendation.SuggestedCatalogCodes
                        .Contains(
                            item.Code,
                            StringComparer.OrdinalIgnoreCase))
                .Select(item => new
                {
                    catalogItemId = item.Id,

                    code = item.Code,

                    name = item.Name,

                    kind = item.Kind.ToString(),

                    unitOfMeasure = item.UnitOfMeasure
                })
                .ToArray();

            // =================================
            // 12. SAVE AI RECOMMENDATIONS
            // =================================

            run.ResultJson = JsonSerializer.Serialize(
                new
                {
                    recommendation,

                    sourceVisionRunId =
                        eligibility.SourceVisionRunId,

                    sourceTriageRunId =
                        eligibility.SourceTriageRunId,

                    sourceHumanReviewId =
                        eligibility.LatestHumanReviewId,

                    suggestedItems
                });

            run.Status = AiRunStatus.Completed;

            run.CompletedAtUtc = DateTime.UtcNow;

            await _db.SaveChangesAsync(cancellationToken);

            // =================================
            // 13. RETURN SUCCESSFUL AI RESULT
            // =================================

            return Ok(new
            {
                runId = run.Id,

                agentType = "RepairEstimator",

                status = "Completed",

                model = _agent.ModelName,

                inspectionId,

                sourceVisionRunId =
                    eligibility.SourceVisionRunId,

                sourceTriageRunId =
                    eligibility.SourceTriageRunId,

                sourceHumanReviewId =
                    eligibility.LatestHumanReviewId,

                recommendation,

                suggestedItems,

                requiresExpertReview = true,

                isFormalEstimate = false,

                message =
                    "Repair recommendations saved. Technician review is required before formal estimation."
            });
        }
        catch (OperationCanceledException)
            when (cancellationToken.IsCancellationRequested)
        {
            // Record cancellation using a separate
            // token because the request was canceled.

            run.Status = AiRunStatus.Failed;

            run.ErrorSummary = "AI request canceled.";

            run.CompletedAtUtc = DateTime.UtcNow;

            try
            {
                await _db.SaveChangesAsync(
                    CancellationToken.None);
            }
            catch (Exception saveException)
            {
                _logger.LogError(
                    saveException,
                    "Unable to record canceled Agent 3 run {RunId}",
                    run.Id);
            }

            throw;
        }
        catch (Exception exception)
        {
            _logger.LogError(
                exception,
                "Agent 3 inspection run {RunId} failed",
                run.Id);

            run.Status = AiRunStatus.Failed;

            run.ErrorSummary =
                "Repair recommendations could not be completed.";

            run.CompletedAtUtc = DateTime.UtcNow;

            await _db.SaveChangesAsync(
                CancellationToken.None);

            return StatusCode(502, new
            {
                runId = run.Id,

                message =
                    "Agent 3 analysis failed. Check backend logs."
            });
        }
    }

    // ========================================
    // GET — AGENT 3 EXECUTION HISTORY
    // ========================================

    [HttpGet("runs")]
    public async Task<IActionResult> GetRuns(
        Guid inspectionId,
        CancellationToken cancellationToken)
    {
        var inspectionExists =
            await _db.InspectionReports
                .AsNoTracking()
                .AnyAsync(
                    x => x.Id == inspectionId,
                    cancellationToken);

        if (!inspectionExists)
        {
            return NotFound(new
            {
                message = "Inspection not found."
            });
        }

        var runs = await _db.AiAgentRuns
            .AsNoTracking()
            .Where(x =>
                x.InspectionReportId == inspectionId &&
                x.AgentType == AiAgentType.RepairEstimator)
            .OrderByDescending(x => x.CreatedAtUtc)
            .Take(20)
            .ToListAsync(cancellationToken);

        return Ok(runs.Select(run => new
        {
            id = run.Id,

            agentType = run.AgentType.ToString(),

            status = run.Status.ToString(),

            modelName = run.ModelName,

            resultJson = run.ResultJson,

            errorSummary = run.ErrorSummary,

            createdAtUtc = run.CreatedAtUtc,

            startedAtUtc = run.StartedAtUtc,

            completedAtUtc = run.CompletedAtUtc
        }));
    }

    // ========================================
    // READ RELEVANT SAVED AI FINDINGS
    // ========================================

    private static string? ExtractHighlights(
        string? json,
        string wrapper)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        try
        {
            using var document =
                JsonDocument.Parse(json);

            var root = document.RootElement;

            if (root.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            // Support nested "assessment" or "triage".

            foreach (var property in root.EnumerateObject())
            {
                if (string.Equals(
                    property.Name,
                    wrapper,
                    StringComparison.OrdinalIgnoreCase) &&
                    property.Value.ValueKind ==
                        JsonValueKind.Object)
                {
                    root = property.Value;
                    break;
                }
            }

            var allowedFields = new HashSet<string>(
                StringComparer.OrdinalIgnoreCase)
            {
                "summary",
                "reason",
                "rationale",
                "priority",
                "reviewPriority",
                "evidenceStatus",
                "identityConcern",
                "evidenceSufficient",
                "blocksRepairEstimation",
                "visibleFindings",
                "riskFlags",
                "recommendedActions"
            };

            var highlights = new List<string>();

            foreach (var property in root.EnumerateObject())
            {
                if (!allowedFields.Contains(property.Name))
                {
                    continue;
                }

                var value = property.Value;

                if (value.ValueKind ==
                    JsonValueKind.String)
                {
                    highlights.Add(
                        $"{property.Name}: {value.GetString()}");
                }
                else if (
                    value.ValueKind == JsonValueKind.True ||
                    value.ValueKind == JsonValueKind.False)
                {
                    highlights.Add(
                        $"{property.Name}: {value.GetBoolean()}");
                }
                else if (value.ValueKind ==
                         JsonValueKind.Array)
                {
                    var list = value.EnumerateArray()
                        .Where(x =>
                            x.ValueKind ==
                                JsonValueKind.String)
                        .Take(8)
                        .Select(x => x.GetString())
                        .Where(x =>
                            !string.IsNullOrWhiteSpace(x));

                    highlights.Add(
                        $"{property.Name}: {string.Join("; ", list)}");
                }
            }

            var result = string.Join(
                Environment.NewLine,
                highlights);

            if (string.IsNullOrWhiteSpace(result))
            {
                return null;
            }

            return result.Length > 2500
                ? result[..2500]
                : result;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
