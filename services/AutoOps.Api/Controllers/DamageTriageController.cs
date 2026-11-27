
using System.Security.Claims;

using AutoOps.Api.Data;
using AutoOps.Api.Models;
using AutoOps.Api.Services;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AutoOps.Api.Controllers;

// ============================================
// AGENT 2 — DAMAGE TRIAGE CONTROLLER
// ============================================

[ApiController]
[Route("api/inspections/{inspectionId:guid}/ai/triage")]
[Authorize(
    Roles = "Administrator,ServiceManager,ServiceAdvisor")]
public sealed class DamageTriageController : ControllerBase
{
    private readonly AutoOpsDbContext _db;

    private readonly DamageTriageExecutionService
        _execution;

    public DamageTriageController(
        AutoOpsDbContext db,
        DamageTriageExecutionService execution)
    {
        _db = db;
        _execution = execution;
    }

    // ========================================
    // GET — SAVED DAMAGE TRIAGE RUNS
    // ========================================

    [HttpGet("runs")]
    public async Task<IActionResult> GetRuns(
        Guid inspectionId,
        CancellationToken cancellationToken)
    {
        // Verify that the inspection exists.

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

        // Load the existing saved audit history.

        var runs = await _db.AiAgentRuns
            .AsNoTracking()
            .Where(x =>
                x.InspectionReportId == inspectionId &&
                x.AgentType == AiAgentType.DamageTriage)
            .OrderByDescending(x => x.CreatedAtUtc)
            .ThenByDescending(x => x.Id)
            .Take(20)
            .ToListAsync(cancellationToken);

        // Preserve the API shape used by
        // the existing React frontend.

        return Ok(runs.Select(run => new
        {
            id = run.Id,

            agentType = run.AgentType.ToString(),

            status = run.Status.ToString(),

            modelName = run.ModelName,

            promptVersion = run.PromptVersion,

            createdAtUtc = run.CreatedAtUtc,

            startedAtUtc = run.StartedAtUtc,

            completedAtUtc = run.CompletedAtUtc,

            resultJson = run.ResultJson,

            errorSummary = run.ErrorSummary
        }));
    }

    // ========================================
    // POST — RUN AGENT 2
    // ========================================

    [HttpPost("run")]
    public async Task<IActionResult> Run(
        Guid inspectionId,
        CancellationToken cancellationToken)
    {
        // ====================================
        // 1. AUTHENTICATE THE REQUESTING USER
        // ====================================

        var rawUserId =
            User.FindFirstValue(ClaimTypes.NameIdentifier);

        if (!Guid.TryParse(rawUserId, out var userId))
        {
            return Unauthorized(new
            {
                message =
                    "A valid user session is required."
            });
        }

        // ====================================
        // 2. CALL SHARED EXECUTION SERVICE
        // ====================================

        // The service handles:
        //
        // - Finding the latest Vision result
        // - Validating source photographs
        // - Calling Gemini
        // - Recording AI execution history
        // - Saving the Triage decision
        //
        // This controller handles HTTP,
        // authentication and authorization.

        var result = await _execution.RunAsync(
            inspectionId,
            userId,
            cancellationToken);

        // ====================================
        // 3. RETURN ERRORS SAFELY
        // ====================================

        if (!result.Succeeded)
        {
            return StatusCode(
                result.HttpStatusCode,
                new
                {
                    runId = result.RunId,

                    message = result.Message ??
                        "Damage Triage could not run."
                });
        }

        // ====================================
        // 4. RETURN EXISTING SUCCESS FORMAT
        // ====================================

        return Ok(new
        {
            runId = result.RunId,

            agentType = "DamageTriage",

            status = result.Status?.ToString(),

            model = result.ModelName,

            sourceVisionRunId = result.SourceVisionRunId,

            triage = result.Triage
        });
    }
}
