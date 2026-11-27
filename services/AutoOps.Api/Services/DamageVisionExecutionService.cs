
using System.Text.Json;

using AutoOps.Api.Data;
using AutoOps.Api.Models;

using Microsoft.EntityFrameworkCore;

namespace AutoOps.Api.Services;

// ============================================
// AGENT 1 — EXECUTION RESULT
// ============================================

// This result can be consumed by both
// the HTTP controller and the orchestrator.

public sealed class DamageVisionExecutionResult
{
    public int HttpStatusCode { get; init; }

    public Guid? RunId { get; init; }

    public AiRunStatus? Status { get; init; }

    public string? ModelName { get; init; }

    public object? Assessment { get; init; }

    public string? Message { get; init; }

    public bool Succeeded =>
        HttpStatusCode == 200;
}


// ============================================
// AGENT 1 — SHARED EXECUTION SERVICE
// ============================================

public sealed class DamageVisionExecutionService
{
    private readonly AutoOpsDbContext _database;
    private readonly DamageVisionService _vision;

    private readonly ILogger<DamageVisionExecutionService>
        _logger;

    public DamageVisionExecutionService(
        AutoOpsDbContext database,
        DamageVisionService vision,
        ILogger<DamageVisionExecutionService> logger)
    {
        _database = database;
        _vision = vision;
        _logger = logger;
    }

    // ========================================
    // RUN DAMAGE VISION
    // ========================================

    // The requester ID must come from a
    // trusted authenticated backend caller,
    // never from browser-submitted JSON.
    //
    // This service performs execution.
    // Authorization remains the caller's
    // responsibility.
    //
    // The future orchestrator must enforce
    // authorization and workflow prerequisites.

    public async Task<DamageVisionExecutionResult>
        RunAsync(
            Guid inspectionId,
            Guid requestedByUserId,
            CancellationToken cancellationToken = default)
    {
        // ====================================
        // 1. VALIDATE USER ID
        // ====================================

        if (requestedByUserId == Guid.Empty)
        {
            return new DamageVisionExecutionResult
            {
                HttpStatusCode = 401,
                Message =
                    "A valid authenticated user is required."
            };
        }

        // ====================================
        // 2. LOAD INSPECTION
        // ====================================

        var inspection =
            await _database.InspectionReports
                .Include(x => x.Vehicle)
                .FirstOrDefaultAsync(
                    x => x.Id == inspectionId,
                    cancellationToken);

        if (inspection == null)
        {
            return new DamageVisionExecutionResult
            {
                HttpStatusCode = 404,
                Message =
                    "Inspection report not found."
            };
        }

        // ====================================
        // 3. LOAD EVIDENCE PHOTOGRAPHS
        // ====================================

        // Current Gemini Vision implementation
        // supports up to three photographs.
        //
        // Reject a larger set rather than
        // silently ignoring extra evidence.

        var images =
            await _database.InspectionImages
                .AsNoTracking()
                .Where(x =>
                    x.InspectionReportId == inspectionId)
                .OrderByDescending(
                    x => x.UploadedAtUtc)
                .ThenByDescending(x => x.Id)
                .Take(4)
                .ToListAsync(cancellationToken);

        if (images.Count == 0)
        {
            return new DamageVisionExecutionResult
            {
                HttpStatusCode = 400,
                Message =
                    "Upload an inspection photograph before running AI."
            };
        }

        if (images.Count > 3)
        {
            return new DamageVisionExecutionResult
            {
                HttpStatusCode = 409,
                Message =
                    "This Vision implementation supports at most three photographs per inspection. Additional-photo analysis must be implemented before processing this inspection."
            };
        }

        // ====================================
        // 4. CHECK FOR AN ACTIVE VISION RUN
        // ====================================

        // This prevents most accidental
        // repeated executions.
        //
        // A future orchestration upgrade
        // will also need database-level
        // concurrency control and recovery
        // for interrupted executions.

        var activeRun =
            await _database.AiAgentRuns
                .AsNoTracking()
                .AnyAsync(
                    x =>
                        x.InspectionReportId ==
                            inspectionId &&

                        x.AgentType ==
                            AiAgentType.DamageVision &&

                        (
                            x.Status == AiRunStatus.Queued ||
                            x.Status == AiRunStatus.Running
                        ),
                    cancellationToken);

        if (activeRun)
        {
            return new DamageVisionExecutionResult
            {
                HttpStatusCode = 409,
                Message =
                    "A Damage Vision execution is already queued or running for this inspection."
            };
        }

        // ====================================
        // 5. CREATE THE AI AUDIT RECORD
        // ====================================

        var run = new AiAgentRun
        {
            Id = Guid.NewGuid(),

            InspectionReportId = inspectionId,

            RequestedByUserId =
                requestedByUserId,

            AgentType =
                AiAgentType.DamageVision,

            Status =
                AiRunStatus.Queued,

            Provider = "Gemini",

            ModelName = _vision.ModelName,

            PromptVersion = "v1",

            CreatedAtUtc = DateTime.UtcNow
        };

        // Record which actual photographs
        // are submitted to Gemini.

        foreach (var image in images)
        {
            run.EvidenceImages.Add(
                new AiAgentRunEvidence
                {
                    AiAgentRunId = run.Id,

                    InspectionImageId = image.Id,

                    LinkedAtUtc = DateTime.UtcNow
                });
        }

        _database.AiAgentRuns.Add(run);

        await _database.SaveChangesAsync(
            cancellationToken);

        // ====================================
        // 6. MARK EXECUTION AS RUNNING
        // ====================================

        run.Status = AiRunStatus.Running;

        run.StartedAtUtc = DateTime.UtcNow;

        await _database.SaveChangesAsync(
            cancellationToken);

        // ====================================
        // 7. EXECUTE THE REAL GEMINI MODEL
        // ====================================

        try
        {
            var assessment =
                await _vision.AnalyzeAsync(
                    inspection,
                    images,
                    cancellationToken);

            // =================================
            // 8. SAVE STRUCTURED AI OUTPUT
            // =================================

            run.ResultJson =
                JsonSerializer.Serialize(
                    assessment,
                    new JsonSerializerOptions(
                        JsonSerializerDefaults.Web));

            run.Status =
                assessment.EvidenceStatus ==
                    "NeedsMoreEvidence"
                    ? AiRunStatus.NeedsMoreEvidence
                    : AiRunStatus.Completed;

            run.CompletedAtUtc =
                DateTime.UtcNow;

            run.ErrorSummary = null;

            await _database.SaveChangesAsync(
                cancellationToken);

            // =================================
            // 9. RETURN EXECUTION RESULT
            // =================================

            return new DamageVisionExecutionResult
            {
                HttpStatusCode = 200,

                RunId = run.Id,

                Status = run.Status,

                ModelName = run.ModelName,

                Assessment = assessment
            };
        }

        // ====================================
        // 10. CLIENT CANCELLATION
        // ====================================

        catch (OperationCanceledException)
            when (cancellationToken.IsCancellationRequested)
        {
            run.Status = AiRunStatus.Failed;

            run.ErrorSummary =
                "Damage Vision execution was canceled.";

            run.CompletedAtUtc =
                DateTime.UtcNow;

            try
            {
                await _database.SaveChangesAsync(
                    CancellationToken.None);
            }
            catch (Exception saveException)
            {
                _logger.LogError(
                    saveException,
                    "Unable to record canceled Vision run {RunId}",
                    run.Id);
            }

            throw;
        }

        // ====================================
        // 11. EXECUTION FAILURE
        // ====================================

        catch (Exception exception)
        {
            _logger.LogError(
                exception,
                "Damage Vision run {RunId} failed",
                run.Id);

            run.Status = AiRunStatus.Failed;

            // Do not expose provider errors,
            // API keys or raw exceptions.

            run.ErrorSummary =
                "AI analysis could not be completed.";

            run.CompletedAtUtc =
                DateTime.UtcNow;

            await _database.SaveChangesAsync(
                CancellationToken.None);

            return new DamageVisionExecutionResult
            {
                HttpStatusCode = 502,

                RunId = run.Id,

                Status = AiRunStatus.Failed,

                Message =
                    "AI analysis failed. Check backend logs."
            };
        }
    }
}
