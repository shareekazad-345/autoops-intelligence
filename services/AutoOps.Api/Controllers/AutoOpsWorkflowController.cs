
using System.Security.Claims;

using AutoOps.Api.Services;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AutoOps.Api.Controllers;

// ============================================
// AUTOOPS MULTI-AGENT WORKFLOW API
// ============================================

[ApiController]
[Route("api/inspections/{inspectionId:guid}/workflow")]
[Authorize(
    Roles = "Administrator,ServiceManager,ServiceAdvisor")]
public sealed class AutoOpsWorkflowController
    : ControllerBase
{
    private readonly AutoOpsWorkflowOrchestrator
        _orchestrator;

    private readonly InitialInspectionWorkflowService
        _execution;

    public AutoOpsWorkflowController(
        AutoOpsWorkflowOrchestrator orchestrator,
        InitialInspectionWorkflowService execution)
    {
        _orchestrator = orchestrator;
        _execution = execution;
    }

    // ========================================
    // GET — CURRENT WORKFLOW STATUS
    // ========================================

    [HttpGet]
    public async Task<IActionResult> GetWorkflow(
        Guid inspectionId,
        CancellationToken cancellationToken)
    {
        // Preserve the existing endpoint used
        // by MultiAgentWorkflowPanel.tsx.

        var result = await _orchestrator.GetStatusAsync(
            inspectionId,
            cancellationToken);

        if (result == null)
        {
            return NotFound(new
            {
                message = "Inspection not found."
            });
        }

        return Ok(result);
    }

    // ========================================
    // POST — AGENT 1 → AGENT 2 WORKFLOW
    // ========================================

    [HttpPost("run-initial-analysis")]
    public async Task<IActionResult> RunInitialAnalysis(
        Guid inspectionId,
        CancellationToken cancellationToken)
    {
        // User identity comes from the
        // authenticated session, not JSON.

        var rawUserId =
            User.FindFirstValue(ClaimTypes.NameIdentifier);

        if (!Guid.TryParse(rawUserId, out var userId))
        {
            return Unauthorized(new
            {
                message =
                    "A valid authenticated session is required."
            });
        }

        // Invoke the reusable execution service.

        var result = await _execution.RunAsync(
            inspectionId,
            userId,
            cancellationToken);

        return StatusCode(
            result.HttpStatusCode,
            new
            {
                inspectionId = result.InspectionId,

                outcome = result.Outcome,

                message = result.Message,

                visionRunId = result.VisionRunId,

                triageRunId = result.TriageRunId,

                visionStatus = result.VisionStatus,

                triageStatus = result.TriageStatus,

                humanReviewRequired =
                    result.HumanReviewRequired
            });
    }
}
