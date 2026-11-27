
using System.Security.Claims;
using System.Text.Json;

using AutoOps.Api.Data;
using AutoOps.Api.Models;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AutoOps.Api.Controllers;

// ============================================
// HUMAN REVIEW REQUEST
// ============================================

public sealed class SubmitHumanReviewRequest
{
    public string Decision { get; set; } = "";

    public string Reason { get; set; } = "";

    // Required for approval to ensure the reviewer
    // is acting on the expected AI executions.
    public Guid? SourceVisionRunId { get; set; }

    public Guid? SourceTriageRunId { get; set; }
}

// ============================================
// HUMAN REVIEW CONTROLLER
// ============================================

[ApiController]
[Route("api/inspections/{inspectionId:guid}/reviews")]
[Authorize(Roles = "Administrator,ServiceManager")]
public sealed class InspectionHumanReviewsController : ControllerBase
{
    private readonly AutoOpsDbContext _db;

    public InspectionHumanReviewsController(
        AutoOpsDbContext db)
    {
        _db = db;
    }

    // ========================================
    // GET SAVED HUMAN REVIEW HISTORY
    // ========================================

    [HttpGet]
    public async Task<IActionResult> GetReviews(
        Guid inspectionId,
        CancellationToken cancellationToken)
    {
        var exists = await _db.InspectionReports
            .AsNoTracking()
            .AnyAsync(
                x => x.Id == inspectionId,
                cancellationToken);

        if (!exists)
        {
            return NotFound(new
            {
                message = "Inspection not found."
            });
        }

        var reviews = await _db.InspectionHumanReviews
            .AsNoTracking()
            .Where(x => x.InspectionReportId == inspectionId)
            .OrderByDescending(x => x.CreatedAtUtc)
            .ThenByDescending(x => x.Id)
            .Take(50)
            .ToListAsync(cancellationToken);

        return Ok(reviews.Select(x => new
        {
            id = x.Id,
            inspectionReportId = x.InspectionReportId,
            reviewedByUserId = x.ReviewedByUserId,
            decision = x.Decision.ToString(),
            reason = x.Reason,
            sourceVisionRunId = x.SourceVisionRunId,
            sourceTriageRunId = x.SourceTriageRunId,
            createdAtUtc = x.CreatedAtUtc
        }));
    }

    // ========================================
    // SUBMIT A HUMAN REVIEW
    // ========================================

    [HttpPost]
    public async Task<IActionResult> SubmitReview(
        Guid inspectionId,
        [FromBody] SubmitHumanReviewRequest request,
        CancellationToken cancellationToken)
    {
        // 1. Use the authenticated identity.
        // Never accept the reviewer ID from the browser.

        var rawUserId = User.FindFirstValue(
            ClaimTypes.NameIdentifier);

        if (!Guid.TryParse(rawUserId, out var reviewerId))
        {
            return Unauthorized(new
            {
                message = "A valid user session is required."
            });
        }

        if (request == null)
        {
            return BadRequest(new
            {
                message = "Review details are required."
            });
        }

        // 2. Validate the decision and mandatory reason.

        if (!Enum.TryParse<HumanReviewDecision>(
                request.Decision,
                ignoreCase: true,
                out var decision) ||
            !Enum.IsDefined(decision))
        {
            return BadRequest(new
            {
                message =
                    "Decision must be RequestMoreEvidence, Reject, or Approve."
            });
        }

        var reason = request.Reason?.Trim() ?? "";

        if (reason.Length < 10 || reason.Length > 2000)
        {
            return BadRequest(new
            {
                message =
                    "Review reason must contain 10 to 2000 characters."
            });
        }

        // 3. Load the inspection from PostgreSQL.

        var inspection = await _db.InspectionReports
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

        // 4. Load actual AI history.
        // Ignore failed runs when selecting a usable result.

        var aiRuns = await _db.AiAgentRuns
            .AsNoTracking()
            .Where(x => x.InspectionReportId == inspectionId)
            .OrderByDescending(x => x.CreatedAtUtc)
            .ThenByDescending(x => x.Id)
            .ToListAsync(cancellationToken);

        var latestVision = aiRuns.FirstOrDefault(x =>
            x.AgentType == AiAgentType.DamageVision &&
            (x.Status == AiRunStatus.Completed ||
             x.Status == AiRunStatus.NeedsMoreEvidence) &&
            !string.IsNullOrWhiteSpace(x.ResultJson));

        var latestTriage = aiRuns.FirstOrDefault(x =>
            x.AgentType == AiAgentType.DamageTriage &&
            (x.Status == AiRunStatus.Completed ||
             x.Status == AiRunStatus.NeedsMoreEvidence) &&
            !string.IsNullOrWhiteSpace(x.ResultJson));

        // RequestMoreEvidence and Reject can be recorded
        // even when AI analysis is incomplete.
        //
        // Approval has much stricter requirements.

        if (decision == HumanReviewDecision.Approve)
        {
            if (latestVision == null || latestTriage == null)
            {
                return Conflict(new
                {
                    message =
                        "Approval blocked: completed Vision and Triage assessments are required."
                });
            }

            // The browser must identify the exact AI
            // results the reviewer intended to approve.

            if (request.SourceVisionRunId != latestVision.Id ||
                request.SourceTriageRunId != latestTriage.Id)
            {
                return Conflict(new
                {
                    message =
                        "Approval blocked: the selected AI results are missing or outdated. Refresh the review."
                });
            }

            if (!TryReadTriage(
                    latestTriage.ResultJson!,
                    out var triage))
            {
                return Conflict(new
                {
                    message =
                        "Approval blocked: the saved triage result is invalid."
                });
            }

            // Agent 2 must have analyzed the newest
            // successful Agent 1 execution.

            if (triage.SourceVisionRunId != latestVision.Id)
            {
                return Conflict(new
                {
                    message =
                        "Approval blocked: triage is based on an outdated Vision assessment."
                });
            }

            // Do not approve when Agent 2 says the
            // vehicle identity or evidence is uncertain.

            if (triage.IdentityConcern ||
                !triage.EvidenceSufficient ||
                triage.BlocksRepairEstimation ||
                triage.RequiresHumanReview == false)
            {
                return Conflict(new
                {
                    message =
                        "Approval blocked: unresolved identity or evidence concerns remain. Request more evidence and repeat AI review."
                });
            }

            // New photographs uploaded after Vision analysis
            // invalidate the previous AI assessment for approval.

            var newerPhotographs = await _db.InspectionImages
                .AsNoTracking()
                .AnyAsync(
                    image =>
                        image.InspectionReportId == inspectionId &&
                        image.UploadedAtUtc > latestVision.CreatedAtUtc,
                    cancellationToken);

            if (newerPhotographs)
            {
                return Conflict(new
                {
                    message =
                        "Approval blocked: new photographs were uploaded after Vision analysis. Run Vision and Triage again."
                });
            }
        }

        // 5. Create the permanent audit record.

        var review = new InspectionHumanReview
        {
            Id = Guid.NewGuid(),
            InspectionReportId = inspectionId,
            ReviewedByUserId = reviewerId,
            Decision = decision,
            Reason = reason,
            SourceVisionRunId = latestVision?.Id,
            SourceTriageRunId = latestTriage?.Id,
            CreatedAtUtc = DateTime.UtcNow
        };

        // 6. Update the official inspection status.
        //
        // Use EF's property metadata so this works
        // whether the existing Status property is
        // a string or a C# enum.

        var newStatus = decision switch
        {
            HumanReviewDecision.RequestMoreEvidence =>
                "UnderReview",

            HumanReviewDecision.Reject =>
                "Rejected",

            HumanReviewDecision.Approve =>
                "Approved",

            _ => "UnderReview"
        };

        var statusProperty = _db.Entry(inspection)
            .Property(nameof(InspectionReport.Status));

        var statusType = statusProperty.Metadata.ClrType;

        statusProperty.CurrentValue =
            statusType.IsEnum
                ? Enum.Parse(statusType, newStatus)
                : newStatus;

        _db.InspectionHumanReviews.Add(review);

        // Both changes are persisted together by EF Core.

        await _db.SaveChangesAsync(cancellationToken);

        return Ok(new
        {
            message = "Human review recorded successfully.",
            reviewId = review.Id,
            decision = review.Decision.ToString(),
            inspectionStatus = newStatus,
            reviewedByUserId = reviewerId,
            createdAtUtc = review.CreatedAtUtc,
            sourceVisionRunId = review.SourceVisionRunId,
            sourceTriageRunId = review.SourceTriageRunId
        });
    }

    // ========================================
    // READ AGENT 2'S SAFETY DECISION
    // ========================================

    private sealed class SavedTriage
    {
        public Guid SourceVisionRunId { get; set; }

        public bool IdentityConcern { get; set; }

        public bool EvidenceSufficient { get; set; }

        public bool BlocksRepairEstimation { get; set; }

        public bool RequiresHumanReview { get; set; }
    }

    private static bool TryReadTriage(
        string json,
        out SavedTriage result)
    {
        result = new SavedTriage();

        try
        {
            using var document = JsonDocument.Parse(json);

            var root = document.RootElement;

            if (root.TryGetProperty("triage", out var nested))
            {
                root = nested;
            }

            // These properties are mandatory.
            // Missing properties cause approval to fail closed.

            result.SourceVisionRunId = Guid.Parse(
                root.GetProperty("sourceVisionRunId")
                    .GetString() ?? "");

            result.IdentityConcern =
                root.GetProperty("identityConcern")
                    .GetBoolean();

            result.EvidenceSufficient =
                root.GetProperty("evidenceSufficient")
                    .GetBoolean();

            result.BlocksRepairEstimation =
                root.GetProperty("blocksRepairEstimation")
                    .GetBoolean();

            result.RequiresHumanReview =
                root.GetProperty("requiresHumanReview")
                    .GetBoolean();

            return true;
        }
        catch (
            Exception exception
        ) when (
            exception is JsonException ||
            exception is FormatException ||
            exception is InvalidOperationException ||
            exception is KeyNotFoundException)
        {
            return false;
        }
    }
}
