
using System.Text.Json;

using AutoOps.Api.Data;
using AutoOps.Api.Models;

using Microsoft.EntityFrameworkCore;

namespace AutoOps.Api.Services;

// ============================================
// AGENT 2 — EXECUTION RESULT
// ============================================

public sealed class DamageTriageExecutionResult
{
    public int HttpStatusCode { get; init; }

    public Guid? RunId { get; init; }

    public AiRunStatus? Status { get; init; }

    public string? ModelName { get; init; }

    public Guid? SourceVisionRunId { get; init; }

    public object? Triage { get; init; }

    public string? Message { get; init; }

    public bool Succeeded => HttpStatusCode == 200;
}

// ============================================
// AGENT 2 — REUSABLE EXECUTION SERVICE
// ============================================

public sealed class DamageTriageExecutionService
{
    private readonly AutoOpsDbContext _db;
    private readonly DamageTriageService _triage;

    private readonly ILogger<DamageTriageExecutionService>
        _logger;

    public DamageTriageExecutionService(
        AutoOpsDbContext db,
        DamageTriageService triage,
        ILogger<DamageTriageExecutionService> logger)
    {
        _db = db;
        _triage = triage;
        _logger = logger;
    }

    // ========================================
    // EXECUTE DAMAGE TRIAGE
    // ========================================

    // This service is called only by trusted
    // backend code.
    //
    // HTTP controllers must authenticate users,
    // check roles and enforce CSRF protection.
    //
    // A future orchestrator must do the same
    // before calling this service.

    public async Task<DamageTriageExecutionResult> RunAsync(
        Guid inspectionId,
        Guid requestedByUserId,
        CancellationToken cancellationToken = default)
    {
        // ====================================
        // 1. VALIDATE REQUESTING USER
        // ====================================

        if (requestedByUserId == Guid.Empty)
        {
            return Reject(
                401,
                "A valid authenticated user is required.");
        }

        // ====================================
        // 2. LOAD THE REAL INSPECTION
        // ====================================

        var inspection = await _db.InspectionReports
            .AsNoTracking()
            .Include(x => x.Vehicle)
            .FirstOrDefaultAsync(
                x => x.Id == inspectionId,
                cancellationToken);

        if (inspection == null)
        {
            return Reject(
                404,
                "Inspection not found.");
        }

        // ====================================
        // 3. FIND THE LATEST AGENT 1 RUN
        // ====================================

        // Important:
        // Read the latest run overall.
        // Do not silently fall back to an
        // older successful run when a newer
        // Vision execution has failed.

        var visionRun = await _db.AiAgentRuns
            .AsNoTracking()
            .Where(x =>
                x.InspectionReportId == inspectionId &&
                x.AgentType == AiAgentType.DamageVision)
            .OrderByDescending(x => x.CreatedAtUtc)
            .ThenByDescending(x => x.Id)
            .FirstOrDefaultAsync(cancellationToken);

        if (visionRun == null)
        {
            return Reject(
                409,
                "Complete Damage Vision analysis before running Damage Triage.");
        }

        var visionHasResult =
            visionRun.Status == AiRunStatus.Completed ||
            visionRun.Status == AiRunStatus.NeedsMoreEvidence;

        if (!visionHasResult ||
            !visionRun.CompletedAtUtc.HasValue ||
            string.IsNullOrWhiteSpace(visionRun.ResultJson))
        {
            return Reject(
                409,
                "The latest Vision run has no completed assessment. Run Agent 1 again.");
        }

        // ====================================
        // 4. READ THE SAVED VISION JSON
        // ====================================

        DamageVisionAssessment? assessment;

        try
        {
            using var document =
                JsonDocument.Parse(visionRun.ResultJson);

            var root = document.RootElement;

            if (root.ValueKind != JsonValueKind.Object)
            {
                return Reject(
                    409,
                    "The saved Vision assessment is invalid.");
            }

            // Support direct results and older
            // wrapped assessment records.

            foreach (var property in root.EnumerateObject())
            {
                if (string.Equals(
                    property.Name,
                    "assessment",
                    StringComparison.OrdinalIgnoreCase))
                {
                    root = property.Value;
                    break;
                }
            }

            assessment =
                JsonSerializer.Deserialize<DamageVisionAssessment>(
                    root.GetRawText(),
                    new JsonSerializerOptions(
                        JsonSerializerDefaults.Web));
        }
        catch (JsonException)
        {
            return Reject(
                409,
                "The saved Vision assessment contains invalid JSON.");
        }

        if (assessment == null ||
            string.IsNullOrWhiteSpace(assessment.EvidenceStatus) ||
            string.IsNullOrWhiteSpace(assessment.Summary))
        {
            return Reject(
                409,
                "The source Vision assessment is incomplete.");
        }

        // ====================================
        // 5. FIND THE SOURCE PHOTOGRAPHS
        // ====================================

        var imageIds = await _db.AiAgentRunEvidences
            .AsNoTracking()
            .Where(x => x.AiAgentRunId == visionRun.Id)
            .Select(x => x.InspectionImageId)
            .Distinct()
            .ToListAsync(cancellationToken);

        if (imageIds.Count == 0)
        {
            return Reject(
                409,
                "The latest Vision run has no linked photograph evidence.");
        }

        // Avoid using findings from an outdated
        // image collection.

        var evidenceCurrent =
            await IsVisionSourceCurrentAsync(
                inspectionId,
                visionRun,
                imageIds,
                cancellationToken);

        if (!evidenceCurrent)
        {
            return Reject(
                409,
                "Inspection evidence or the Vision assessment has changed. Run Agent 1 again.");
        }

        // ====================================
        // 6. PREVENT DUPLICATE ACTIVE RUNS
        // ====================================

        var alreadyRunning =
            await _db.AiAgentRuns
                .AsNoTracking()
                .AnyAsync(x =>
                    x.InspectionReportId == inspectionId &&
                    x.AgentType == AiAgentType.DamageTriage &&
                    (
                        x.Status == AiRunStatus.Queued ||
                        x.Status == AiRunStatus.Running
                    ),
                    cancellationToken);

        if (alreadyRunning)
        {
            return Reject(
                409,
                "A Damage Triage execution is already queued or running.");
        }

        // ====================================
        // 7. CREATE AUDIT RECORD
        // ====================================

        var run = new AiAgentRun
        {
            Id = Guid.NewGuid(),

            InspectionReportId = inspectionId,

            RequestedByUserId = requestedByUserId,

            AgentType = AiAgentType.DamageTriage,

            Status = AiRunStatus.Queued,

            Provider = "Gemini",

            ModelName = _triage.ModelName,

            PromptVersion = "triage-v1",

            CreatedAtUtc = DateTime.UtcNow
        };

        _db.AiAgentRuns.Add(run);

        foreach (var imageId in imageIds)
        {
            _db.AiAgentRunEvidences.Add(
                new AiAgentRunEvidence
                {
                    AiAgentRunId = run.Id,

                    InspectionImageId = imageId,

                    LinkedAtUtc = DateTime.UtcNow
                });
        }

        bool runSaved = false;

        try
        {
            // =================================
            // 8. SAVE AND START EXECUTION
            // =================================

            await _db.SaveChangesAsync(cancellationToken);

            runSaved = true;

            run.Status = AiRunStatus.Running;

            run.StartedAtUtc = DateTime.UtcNow;

            await _db.SaveChangesAsync(cancellationToken);

            // =================================
            // 9. CALL REAL GEMINI TRIAGE
            // =================================

            var decision = await _triage.AnalyzeAsync(
                inspection,
                assessment,
                visionRun.Id,
                cancellationToken);

            // =================================
            // 10. RECHECK SOURCE EVIDENCE
            // =================================

            // A user might upload a new image
            // while Gemini is analyzing.
            //
            // If that happens, do not accept
            // the outdated assessment.

            var stillCurrent =
                await IsVisionSourceCurrentAsync(
                    inspectionId,
                    visionRun,
                    imageIds,
                    cancellationToken);

            if (!stillCurrent)
            {
                run.Status = AiRunStatus.NeedsMoreEvidence;

                run.ErrorSummary =
                    "Vision evidence changed during Triage execution.";

                run.CompletedAtUtc = DateTime.UtcNow;

                await _db.SaveChangesAsync(cancellationToken);

                return new DamageTriageExecutionResult
                {
                    HttpStatusCode = 409,

                    RunId = run.Id,

                    Status = run.Status,

                    SourceVisionRunId = visionRun.Id,

                    Message =
                        "Inspection evidence changed during Triage. Run Vision again."
                };
            }

            // =================================
            // 11. SAVE THE STRUCTURED RESULT
            // =================================

            run.ResultJson = JsonSerializer.Serialize(
                decision,
                new JsonSerializerOptions(
                    JsonSerializerDefaults.Web));

            // Fail closed if either the identity
            // or evidence is not sufficiently
            // established.

            run.Status =
                decision.BlocksRepairEstimation ||
                decision.IdentityConcern ||
                !decision.EvidenceSufficient
                    ? AiRunStatus.NeedsMoreEvidence
                    : AiRunStatus.Completed;

            run.ErrorSummary = null;

            run.CompletedAtUtc = DateTime.UtcNow;

            await _db.SaveChangesAsync(cancellationToken);

            // =================================
            // 12. RETURN EXECUTION RESULT
            // =================================

            return new DamageTriageExecutionResult
            {
                HttpStatusCode = 200,

                RunId = run.Id,

                Status = run.Status,

                ModelName = run.ModelName,

                SourceVisionRunId = visionRun.Id,

                Triage = decision
            };
        }

        // ====================================
        // 13. HANDLE CLIENT CANCELLATION
        // ====================================

        catch (OperationCanceledException)
            when (cancellationToken.IsCancellationRequested)
        {
            if (runSaved)
            {
                run.Status = AiRunStatus.Failed;

                run.ErrorSummary =
                    "Damage Triage execution was canceled.";

                run.CompletedAtUtc = DateTime.UtcNow;

                try
                {
                    await _db.SaveChangesAsync(
                        CancellationToken.None);
                }
                catch (Exception saveError)
                {
                    _logger.LogError(
                        saveError,
                        "Could not record canceled Triage run {RunId}",
                        run.Id);
                }
            }

            throw;
        }

        // ====================================
        // 14. HANDLE EXECUTION FAILURE
        // ====================================

        catch (Exception exception)
        {
            _logger.LogError(
                exception,
                "Damage Triage run {RunId} failed",
                run.Id);

            if (runSaved)
            {
                run.Status = AiRunStatus.Failed;

                run.ErrorSummary =
                    "AI triage could not be completed.";

                run.CompletedAtUtc = DateTime.UtcNow;

                try
                {
                    await _db.SaveChangesAsync(
                        CancellationToken.None);
                }
                catch (Exception saveError)
                {
                    _logger.LogError(
                        saveError,
                        "Could not save failed Triage run {RunId}",
                        run.Id);
                }
            }

            return new DamageTriageExecutionResult
            {
                HttpStatusCode = 502,

                RunId = runSaved ? run.Id : null,

                Status = AiRunStatus.Failed,

                Message =
                    "AI triage failed. Check backend logs."
            };
        }
    }

    // ========================================
    // VERIFY SOURCE VISION & PHOTOGRAPHS
    // ========================================

    private async Task<bool> IsVisionSourceCurrentAsync(
        Guid inspectionId,
        AiAgentRun sourceVision,
        IReadOnlyCollection<Guid> sourcePhotoIds,
        CancellationToken cancellationToken)
    {
        var latestVisionId = await _db.AiAgentRuns
            .AsNoTracking()
            .Where(x =>
                x.InspectionReportId == inspectionId &&
                x.AgentType == AiAgentType.DamageVision)
            .OrderByDescending(x => x.CreatedAtUtc)
            .ThenByDescending(x => x.Id)
            .Select(x => (Guid?)x.Id)
            .FirstOrDefaultAsync(cancellationToken);

        if (latestVisionId != sourceVision.Id)
        {
            return false;
        }

        var currentPhotos = await _db.InspectionImages
            .AsNoTracking()
            .Where(x =>
                x.InspectionReportId == inspectionId)
            .Select(x => new
            {
                x.Id,
                x.UploadedAtUtc
            })
            .ToListAsync(cancellationToken);

        var sourceSet = sourcePhotoIds.ToHashSet();

        if (sourceSet.Count == 0 ||
            currentPhotos.Count != sourceSet.Count)
        {
            return false;
        }

        return currentPhotos.All(photo =>
            sourceSet.Contains(photo.Id) &&
            photo.UploadedAtUtc <= sourceVision.CreatedAtUtc);
    }

    // ========================================
    // SAFE REJECTION RESPONSE
    // ========================================

    private static DamageTriageExecutionResult Reject(
        int httpStatusCode,
        string message)
    {
        return new DamageTriageExecutionResult
        {
            HttpStatusCode = httpStatusCode,
            Message = message
        };
    }
}
