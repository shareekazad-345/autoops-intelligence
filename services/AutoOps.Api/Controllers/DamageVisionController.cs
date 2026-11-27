
using AutoOps.Api.Data;
using AutoOps.Api.Models;
using AutoOps.Api.Services;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AutoOps.Api.Controllers;

// ============================================
// AGENT 1 — DAMAGE VISION API
// ============================================

[ApiController]
[Route("api/inspections/{inspectionId:guid}/ai/vision")]
[Authorize(
    Roles = "Administrator,ServiceManager,ServiceAdvisor")]
public sealed class DamageVisionController : ControllerBase
{
    private readonly AutoOpsDbContext _database;

    private readonly UserManager<ApplicationUser>
        _users;

    private readonly DamageVisionExecutionService
        _execution;

    public DamageVisionController(
        AutoOpsDbContext database,
        UserManager<ApplicationUser> users,
        DamageVisionExecutionService execution)
    {
        _database = database;
        _users = users;
        _execution = execution;
    }

    // ========================================
    // POST — RUN DAMAGE VISION
    // ========================================

    [HttpPost("run")]
    public async Task<IActionResult> Run(
        Guid inspectionId,
        CancellationToken cancellationToken)
    {
        // ====================================
        // 1. GET THE AUTHENTICATED USER
        // ====================================

        var user = await _users.GetUserAsync(
            User);

        if (user == null)
        {
            return Unauthorized(new
            {
                message =
                    "A valid authenticated session is required."
            });
        }

        // ====================================
        // 2. CALL THE SHARED EXECUTION SERVICE
        // ====================================

        // The controller no longer:
        //
        // - Creates AI run records
        // - Selects evidence images
        // - Calls Gemini directly
        // - Saves AI result JSON
        //
        // Those operations now belong to
        // DamageVisionExecutionService.

        var result =
            await _execution.RunAsync(
                inspectionId,
                user.Id,
                cancellationToken);

        // ====================================
        // 3. HANDLE REJECTED EXECUTIONS
        // ====================================

        if (!result.Succeeded)
        {
            return StatusCode(
                result.HttpStatusCode,
                new
                {
                    runId = result.RunId,

                    message =
                        result.Message ??
                        "Damage Vision could not run."
                });
        }

        // ====================================
        // 4. RETURN THE EXISTING API SHAPE
        // ====================================

        return Ok(new
        {
            runId = result.RunId,

            agentType = "DamageVision",

            status =
                result.Status?.ToString(),

            model = result.ModelName,

            assessment = result.Assessment
        });
    }

    // ========================================
    // GET — DAMAGE VISION EXECUTION HISTORY
    // ========================================

    [HttpGet("runs")]
    public async Task<IActionResult> GetRuns(
        Guid inspectionId,
        CancellationToken cancellationToken)
    {
        // ====================================
        // 1. VERIFY INSPECTION EXISTS
        // ====================================

        var inspectionExists =
            await _database.InspectionReports
                .AsNoTracking()
                .AnyAsync(
                    x => x.Id == inspectionId,
                    cancellationToken);

        if (!inspectionExists)
        {
            return NotFound(new
            {
                message =
                    "Inspection report not found."
            });
        }

        // ====================================
        // 2. LOAD SAVED VISION RUNS
        // ====================================

        var runs =
            await _database.AiAgentRuns
                .AsNoTracking()
                .Include(x => x.EvidenceImages)
                .Where(x =>
                    x.InspectionReportId == inspectionId &&
                    x.AgentType ==
                        AiAgentType.DamageVision)
                .OrderByDescending(
                    x => x.CreatedAtUtc)
                .Take(20)
                .ToListAsync(
                    cancellationToken);

        // ====================================
        // 3. RETURN EXISTING HISTORY FORMAT
        // ====================================

        return Ok(
            runs.Select(run => new
            {
                id = run.Id,

                agentType =
                    run.AgentType.ToString(),

                status =
                    run.Status.ToString(),

                provider = run.Provider,

                modelName = run.ModelName,

                promptVersion = run.PromptVersion,

                resultJson = run.ResultJson,

                errorSummary = run.ErrorSummary,

                createdAtUtc =
                    run.CreatedAtUtc,

                startedAtUtc =
                    run.StartedAtUtc,

                completedAtUtc =
                    run.CompletedAtUtc,

                evidenceImageIds =
                    run.EvidenceImages
                        .Select(
                            image =>
                                image.InspectionImageId)
                        .ToArray()
            }));
    }
}
