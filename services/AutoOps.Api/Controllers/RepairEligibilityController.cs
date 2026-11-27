
using AutoOps.Api.Services;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AutoOps.Api.Controllers;

// ============================================
// REPAIR ESTIMATE ELIGIBILITY API
// ============================================

[ApiController]
[Route("api/inspections/{inspectionId:guid}/estimates")]
[Authorize(
    Roles = "Administrator,ServiceManager,ServiceAdvisor")]
public sealed class RepairEligibilityController : ControllerBase
{
    private readonly RepairEstimateEligibilityService
        _eligibility;

    public RepairEligibilityController(
        RepairEstimateEligibilityService eligibility)
    {
        _eligibility = eligibility;
    }

    // ========================================
    // GET /api/inspections/{id}/estimates/eligibility
    // ========================================

    [HttpGet("eligibility")]
    public async Task<IActionResult> GetEligibility(
        Guid inspectionId,
        CancellationToken cancellationToken)
    {
        // One shared eligibility service.
        // No separate authorization logic here.

        var result = await _eligibility.CheckAsync(
            inspectionId,
            cancellationToken);

        if (result == null)
        {
            return NotFound(new
            {
                message = "Inspection not found."
            });
        }

        // Return the same fields used by
        // the existing React/Console tests.

        return Ok(new
        {
            inspectionId = result.InspectionId,

            inspectionStatus = result.InspectionStatus,

            canCreateEstimate = result.CanCreateEstimate,

            eligibilityStatus = result.EligibilityStatus,

            blockingReasons = result.BlockingReasons,

            sourceVisionRunId = result.SourceVisionRunId,

            sourceTriageRunId = result.SourceTriageRunId,

            latestHumanReviewId =
                result.LatestHumanReviewId,

            latestHumanDecision =
                result.LatestHumanDecision,

            checkedAtUtc = result.CheckedAtUtc
        });
    }
}
