
using AutoOps.Api.Data;
using AutoOps.Api.Models;
using AutoOps.Api.Services;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AutoOps.Api.Controllers;

// ============================================
// AGENT 3 — DEVELOPMENT AI TEST ENDPOINT
// ============================================

[ApiController]
[Route("api/repair-estimates")]
[Authorize(
    Roles = "Administrator,ServiceManager,ServiceAdvisor")]
public sealed class RepairEstimatorAiDemoController
    : ControllerBase
{
    private readonly AutoOpsDbContext _db;
    private readonly RepairEstimatorAiService _agent;
    private readonly IWebHostEnvironment _environment;
    private readonly ILogger<RepairEstimatorAiDemoController>
        _logger;

    public RepairEstimatorAiDemoController(
        AutoOpsDbContext db,
        RepairEstimatorAiService agent,
        IWebHostEnvironment environment,
        ILogger<RepairEstimatorAiDemoController> logger)
    {
        _db = db;
        _agent = agent;
        _environment = environment;
        _logger = logger;
    }

    // ========================================
    // RUN GEMINI WITH SYNTHETIC REPAIR EVIDENCE
    // ========================================

    [HttpPost("ai-demo-preview")]
    public async Task<IActionResult> RunDemo(
        CancellationToken cancellationToken)
    {
        // This endpoint must not exist for
        // normal production users.

        if (_environment.EnvironmentName != "Development")
        {
            return NotFound();
        }

        // ====================================
        // 1. LOAD DEMO CATALOG FROM POSTGRESQL
        // ====================================

        var items = await _db.RepairCatalogItems
            .AsNoTracking()
            .Where(x =>
                x.IsActive &&
                (
                    x.Code == "DEMO-BUMPER-01" ||
                    x.Code == "DEMO-LABOR-01"
                ))
            .ToListAsync(cancellationToken);

        if (items.Count != 2)
        {
            return Conflict(new
            {
                message =
                    "The demonstration bumper and labor items are both required."
            });
        }

        // Only accept the known demonstration data.
        // Never silently mix genuine workshop prices
        // into a fictional development test.

        if (items.Any(x =>
            !x.Code.StartsWith(
                "DEMO-",
                StringComparison.OrdinalIgnoreCase) ||
            !(x.PriceSource?.TrimStart().StartsWith(
                "DEMO",
                StringComparison.OrdinalIgnoreCase) ?? false) ||
            x.PriceVerifiedAtUtc.HasValue))
        {
            return Conflict(new
            {
                message =
                    "Demo data must be clearly labeled and unverified."
            });
        }

        // ====================================
        // 2. DEFINE SYNTHETIC TEST SCENARIO
        // ====================================

        const string scenario = """
            SYNTHETIC DEVELOPMENT TEST — NO REAL VEHICLE

            A fictional vehicle has a front bumper
            with an obvious through-crack and broken
            mounting tabs.

            In this hypothetical training case,
            a matching vehicle identity and clear
            close-up photographs have already been
            established.

            No hidden structural damage has been
            confirmed.

            A technician still needs to inspect
            the bumper, brackets, surrounding body
            panels and safety components.

            Consider whether any items in the
            provided small demonstration catalog
            could be relevant to a repair proposal.

            Do not invent labor hours.
            Do not calculate monetary amounts.
            Do not claim that replacement is
            necessary without professional review.
            """;

        // ====================================
        // 3. CALL THE REAL GEMINI SERVICE
        // ====================================

        try
        {
            var recommendation =
                await _agent.RecommendAsync(
                    scenario,
                    items,
                    cancellationToken);

            // =================================
            // 4. RESOLVE RECOMMENDED ITEM CODES
            // =================================

            var suggestions = items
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
                .ToList();

            // No prices are returned.
            // No formal estimate is saved.

            return Ok(new
            {
                mode = "DEMO_AI_RECOMMENDATION",
                agentType = "RepairEstimator",
                provider = "Google Gemini",
                model = _agent.ModelName,

                isSyntheticScenario = true,
                isFormalEstimate = false,
                createsDatabaseRecord = false,
                requiresHumanApproval = true,

                recommendation,
                suggestedItems = suggestions,

                message =
                    "Real Gemini recommendation using synthetic evidence. Not a quotation or repair authorization."
            });
        }
        catch (OperationCanceledException)
            when (!cancellationToken.IsCancellationRequested)
        {
            return StatusCode(504, new
            {
                message =
                    "Gemini recommendation request timed out."
            });
        }
        catch (Exception exception)
        {
            // Keep provider details in backend logs.
            // Do not expose keys or raw prompts.

            _logger.LogError(
                exception,
                "Agent 3 Gemini demo recommendation failed");

            return StatusCode(502, new
            {
                message =
                    "Agent 3 recommendation failed. Check the backend logs."
            });
        }
    }
}
