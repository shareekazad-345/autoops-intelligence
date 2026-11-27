
using System.Data;
using System.Security.Claims;
using System.Text.RegularExpressions;

using AutoOps.Api.Data;
using AutoOps.Api.Models;
using AutoOps.Api.Services;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

using Npgsql;

namespace AutoOps.Api.Controllers;

// ============================================
// FORMAL REPAIR ESTIMATE REQUEST
// ============================================

public sealed class CreateRepairEstimateRequest
{
    public string CurrencyCode { get; set; } = "";

    public List<CreateRepairEstimateLineRequest> Lines
        { get; set; } = new();
}

public sealed class CreateRepairEstimateLineRequest
{
    public Guid CatalogItemId { get; set; }

    public decimal Quantity { get; set; }
}

// ============================================
// FORMAL REPAIR ESTIMATE CONTROLLER
// ============================================

[ApiController]
[Route("api/inspections/{inspectionId:guid}/estimates")]
[Authorize(
    Roles = "Administrator,ServiceManager,ServiceAdvisor")]
public sealed class RepairEstimatesController : ControllerBase
{
    private readonly AutoOpsDbContext _db;

    private readonly RepairEstimateEligibilityService
        _eligibility;

    public RepairEstimatesController(
        AutoOpsDbContext db,
        RepairEstimateEligibilityService eligibility)
    {
        _db = db;
        _eligibility = eligibility;
    }

    // ========================================
    // CREATE FORMAL REPAIR ESTIMATE
    // ========================================

    [HttpPost]
    public async Task<IActionResult> CreateEstimate(
        Guid inspectionId,
        [FromBody] CreateRepairEstimateRequest request,
        CancellationToken cancellationToken)
    {
        // ====================================
        // 1. AUTHENTICATED USER
        // ====================================

        var rawUserId = User.FindFirstValue(
            ClaimTypes.NameIdentifier);

        if (!Guid.TryParse(
                rawUserId,
                out var userId))
        {
            return Unauthorized(new
            {
                message =
                    "A valid authenticated session is required."
            });
        }

        if (request == null)
        {
            return BadRequest(new
            {
                message =
                    "Estimate details are required."
            });
        }

        var currency = (request.CurrencyCode ?? "")
            .Trim()
            .ToUpperInvariant();

        if (!Regex.IsMatch(
                currency,
                @"\A[A-Z]{3}\z"))
        {
            return BadRequest(new
            {
                message =
                    "A valid three-letter currency is required."
            });
        }

        // ====================================
        // 2. SERIALIZABLE TRANSACTION
        // ====================================

        // Eligibility and price checks happen
        // inside the same transaction as saving
        // the formal estimate.

        try
        {
            await using var transaction =
                await _db.Database.BeginTransactionAsync(
                    IsolationLevel.Serializable,
                    cancellationToken);

            // =================================
            // 3. SHARED ELIGIBILITY CHECK
            // =================================

            var eligibility =
                await _eligibility.CheckAsync(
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
                        "Repair estimate creation blocked by server-side eligibility checks.",

                    inspectionId,

                    canCreateEstimate = false,

                    blockingReasons =
                        eligibility.BlockingReasons
                });
            }

            // Approval-related IDs are supplied
            // by the trusted service, not by
            // the browser.

            if (!eligibility.LatestHumanReviewId.HasValue ||
                !eligibility.SourceVisionRunId.HasValue ||
                !eligibility.SourceTriageRunId.HasValue)
            {
                return Conflict(new
                {
                    message =
                        "Required approved inspection references are missing."
                });
            }

            // =================================
            // 4. VALIDATE ESTIMATE LINES
            // =================================

            if (request.Lines == null ||
                request.Lines.Count == 0 ||
                request.Lines.Count > 30)
            {
                return BadRequest(new
                {
                    message =
                        "Provide between 1 and 30 catalog items."
                });
            }

            var catalogIds = request.Lines
                .Select(x => x.CatalogItemId)
                .ToList();

            if (catalogIds.Any(
                    x => x == Guid.Empty))
            {
                return BadRequest(new
                {
                    message =
                        "Every line requires a valid catalog item ID."
                });
            }

            if (catalogIds.Distinct().Count() !=
                catalogIds.Count)
            {
                return BadRequest(new
                {
                    message =
                        "Duplicate catalog items are not allowed. Combine their quantities."
                });
            }

            foreach (var requestedLine in request.Lines)
            {
                if (requestedLine.Quantity <= 0 ||
                    requestedLine.Quantity > 10000 ||
                    decimal.Round(
                        requestedLine.Quantity, 3) !=
                        requestedLine.Quantity)
                {
                    return BadRequest(new
                    {
                        message =
                            "Quantities must be positive, at most 10000, with up to three decimal places."
                    });
                }
            }

            // =================================
            // 5. READ CATALOG FROM POSTGRESQL
            // =================================

            var items =
                await _db.RepairCatalogItems
                    .AsNoTracking()
                    .Where(x =>
                        catalogIds.Contains(x.Id))
                    .ToListAsync(cancellationToken);

            var catalog = items.ToDictionary(
                x => x.Id);

            if (catalog.Count != catalogIds.Count)
            {
                return BadRequest(new
                {
                    message =
                        "One or more catalog items do not exist."
                });
            }

            // =================================
            // 6. CREATE DRAFT ESTIMATE
            // =================================

            var now = DateTime.UtcNow;

            var estimate = new RepairEstimate
            {
                Id = Guid.NewGuid(),

                InspectionReportId = inspectionId,

                SourceHumanReviewId =
                    eligibility.LatestHumanReviewId.Value,

                SourceVisionRunId =
                    eligibility.SourceVisionRunId.Value,

                SourceTriageRunId =
                    eligibility.SourceTriageRunId.Value,

                CreatedByUserId = userId,

                Status = RepairEstimateStatus.Draft,

                CurrencyCode = currency,

                CreatedAtUtc = now,

                UpdatedAtUtc = now
            };

            decimal partsSubtotal = 0m;
            decimal laborSubtotal = 0m;

            // =================================
            // 7. VALIDATE AND PRICE EACH LINE
            // =================================

            foreach (var requestedLine in request.Lines)
            {
                var item =
                    catalog[requestedLine.CatalogItemId];

                if (!item.IsActive)
                {
                    return BadRequest(new
                    {
                        message =
                            $"Catalog item {item.Code} is inactive."
                    });
                }

                // --------------------------------
                // NEVER USE DEMONSTRATION PRICES
                // --------------------------------

                var isDemo =
                    item.Code.StartsWith(
                        "DEMO-",
                        StringComparison.OrdinalIgnoreCase) ||
                    (item.PriceSource?.TrimStart()
                        .StartsWith(
                            "DEMO",
                            StringComparison.OrdinalIgnoreCase)
                        ?? false);

                if (isDemo)
                {
                    return BadRequest(new
                    {
                        message =
                            $"Catalog item {item.Code} contains demonstration pricing and cannot be used in a formal repair estimate."
                    });
                }

                // --------------------------------
                // REQUIRE THE REQUESTED CURRENCY
                // --------------------------------

                if (!string.Equals(
                        item.CurrencyCode,
                        currency,
                        StringComparison.Ordinal))
                {
                    return BadRequest(new
                    {
                        message =
                            $"Catalog item {item.Code} uses a different currency."
                    });
                }

                // --------------------------------
                // REQUIRE VERIFIED POSITIVE PRICE
                // --------------------------------

                if (item.UnitPrice <= 0 ||
                    !item.PriceVerifiedAtUtc.HasValue ||
                    string.IsNullOrWhiteSpace(item.PriceSource))
                {
                    return BadRequest(new
                    {
                        message =
                            $"Catalog item {item.Code} has no verified positive price."
                    });
                }

                // --------------------------------
                // CHECK THE ACTUAL VERIFICATION AUDIT
                // --------------------------------

                var latestVerification =
                    await _db.RepairPriceVerificationRecords
                        .AsNoTracking()
                        .Where(x =>
                            x.RepairCatalogItemId == item.Id)
                        .OrderByDescending(x => x.CreatedAtUtc)
                        .ThenByDescending(x => x.Id)
                        .FirstOrDefaultAsync(
                            cancellationToken);

                if (latestVerification == null ||
                    latestVerification.Action !=
                        RepairPriceVerificationAction.Verified)
                {
                    return BadRequest(new
                    {
                        message =
                            $"Catalog item {item.Code} has no valid price verification audit record."
                    });
                }

                // The current price, currency,
                // source and verification timestamp
                // must match the latest audit record.

                var verificationMatches =
                    item.PriceVerifiedAtUtc.Value ==
                        latestVerification.CreatedAtUtc &&

                    item.UnitPrice ==
                        latestVerification.UnitPriceSnapshot &&

                    string.Equals(
                        item.CurrencyCode,
                        latestVerification.CurrencyCodeSnapshot,
                        StringComparison.Ordinal) &&

                    string.Equals(
                        item.PriceSource?.Trim(),
                        latestVerification.PriceSourceSnapshot?.Trim(),
                        StringComparison.Ordinal);

                if (!verificationMatches)
                {
                    return BadRequest(new
                    {
                        message =
                            $"Catalog item {item.Code} has changed since its last verification. Reverification is required."
                    });
                }

                // --------------------------------
                // VERIFY ITEM UNITS
                // --------------------------------

                if (item.Kind == RepairCatalogItemKind.Part)
                {
                    if (item.UnitOfMeasure != "each" ||
                        decimal.Truncate(
                            requestedLine.Quantity) !=
                            requestedLine.Quantity)
                    {
                        return BadRequest(new
                        {
                            message =
                                $"Part {item.Code} requires whole-number quantities."
                        });
                    }
                }
                else if (
                    item.Kind == RepairCatalogItemKind.Labor)
                {
                    if (item.UnitOfMeasure != "hour")
                    {
                        return BadRequest(new
                        {
                            message =
                                $"Labor item {item.Code} must use hours."
                        });
                    }
                }
                else
                {
                    return BadRequest(new
                    {
                        message =
                            $"Catalog item {item.Code} has an unsupported kind."
                    });
                }

                // --------------------------------
                // SERVER-SIDE DECIMAL CALCULATION
                // --------------------------------

                var lineTotal = decimal.Round(
                    checked(
                        requestedLine.Quantity *
                        item.UnitPrice),
                    2,
                    MidpointRounding.AwayFromZero);

                if (lineTotal <= 0 ||
                    lineTotal >=
                        100_000_000_000_000m)
                {
                    return BadRequest(new
                    {
                        message =
                            $"Calculated amount for {item.Code} is outside supported limits."
                    });
                }

                // --------------------------------
                // SNAPSHOT CATALOG DETAILS
                // --------------------------------

                estimate.Lines.Add(
                    new RepairEstimateLine
                    {
                        Id = Guid.NewGuid(),

                        RepairEstimateId = estimate.Id,

                        RepairCatalogItemId = item.Id,

                        ItemCode = item.Code,

                        ItemName = item.Name,

                        Kind = item.Kind,

                        UnitOfMeasure = item.UnitOfMeasure,

                        Quantity = requestedLine.Quantity,

                        UnitPrice = item.UnitPrice,

                        LineTotal = lineTotal
                    });

                if (item.Kind ==
                    RepairCatalogItemKind.Part)
                {
                    partsSubtotal = checked(
                        partsSubtotal + lineTotal);
                }
                else
                {
                    laborSubtotal = checked(
                        laborSubtotal + lineTotal);
                }
            }

            // =================================
            // 8. FINAL TOTAL VALIDATION
            // =================================

            var totalAmount = checked(
                partsSubtotal + laborSubtotal);

            if (partsSubtotal >=
                    100_000_000_000_000m ||
                laborSubtotal >=
                    100_000_000_000_000m ||
                totalAmount >=
                    100_000_000_000_000m)
            {
                return BadRequest(new
                {
                    message =
                        "Estimate total exceeds supported monetary limits."
                });
            }

            estimate.PartsSubtotal = partsSubtotal;

            estimate.LaborSubtotal = laborSubtotal;

            estimate.TotalAmount = totalAmount;

            // =================================
            // 9. SAVE ESTIMATE AND ALL LINES
            // =================================

            _db.RepairEstimates.Add(estimate);

            await _db.SaveChangesAsync(
                cancellationToken);

            await transaction.CommitAsync(
                cancellationToken);

            // =================================
            // 10. RETURN CREATED ESTIMATE
            // =================================

            return StatusCode(201, new
            {
                message =
                    "Repair estimate created successfully.",

                estimate = new
                {
                    id = estimate.Id,

                    inspectionId =
                        estimate.InspectionReportId,

                    status =
                        estimate.Status.ToString(),

                    currencyCode =
                        estimate.CurrencyCode,

                    partsSubtotal =
                        estimate.PartsSubtotal,

                    laborSubtotal =
                        estimate.LaborSubtotal,

                    totalAmount =
                        estimate.TotalAmount,

                    sourceHumanReviewId =
                        estimate.SourceHumanReviewId,

                    sourceVisionRunId =
                        estimate.SourceVisionRunId,

                    sourceTriageRunId =
                        estimate.SourceTriageRunId,

                    createdAtUtc =
                        estimate.CreatedAtUtc,

                    lines = estimate.Lines.Select(
                        x => new
                        {
                            catalogItemId =
                                x.RepairCatalogItemId,

                            code = x.ItemCode,

                            name = x.ItemName,

                            kind = x.Kind.ToString(),

                            quantity = x.Quantity,

                            unitOfMeasure =
                                x.UnitOfMeasure,

                            unitPrice = x.UnitPrice,

                            lineTotal = x.LineTotal
                        })
                }
            });
        }
        catch (OverflowException)
        {
            return BadRequest(new
            {
                message =
                    "Estimate calculation exceeds supported monetary limits."
            });
        }
        catch (PostgresException exception)
            when (
                exception.SqlState ==
                PostgresErrorCodes.SerializationFailure)
        {
            return Conflict(new
            {
                message =
                    "Inspection or pricing data changed during estimate creation. Refresh and retry."
            });
        }
        catch (DbUpdateException exception)
            when (
                exception.InnerException
                    is PostgresException pg &&
                pg.SqlState ==
                    PostgresErrorCodes.SerializationFailure)
        {
            return Conflict(new
            {
                message =
                    "Concurrent changes prevented estimate creation. Refresh and retry."
            });
        }
    }
}
