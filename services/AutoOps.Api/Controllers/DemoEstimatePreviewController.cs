
using System.Text.RegularExpressions;

using AutoOps.Api.Data;
using AutoOps.Api.Models;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AutoOps.Api.Controllers;

// ============================================
// DEVELOPMENT-ONLY ESTIMATE PREVIEW
// ============================================

public sealed class DemoPreviewRequest
{
    public string CurrencyCode { get; set; } = "LKR";

    public List<DemoPreviewLineRequest> Lines { get; set; }
        = new();
}

public sealed class DemoPreviewLineRequest
{
    public Guid CatalogItemId { get; set; }

    public decimal Quantity { get; set; }
}

[ApiController]
[Route("api/repair-estimates")]
[Authorize(
    Roles = "Administrator,ServiceManager,ServiceAdvisor")]
public sealed class DemoEstimatePreviewController : ControllerBase
{
    private readonly AutoOpsDbContext _db;
    private readonly IWebHostEnvironment _environment;

    public DemoEstimatePreviewController(
        AutoOpsDbContext db,
        IWebHostEnvironment environment)
    {
        _db = db;
        _environment = environment;
    }

    // ========================================
    // POST DEVELOPMENT DEMO PREVIEW
    // ========================================

    [HttpPost("demo-preview")]
    public async Task<IActionResult> Preview(
        [FromBody] DemoPreviewRequest request,
        CancellationToken cancellationToken)
    {
        // This is a development testing tool only.
        // It is unavailable outside Development.

        if (_environment.EnvironmentName != "Development")
        {
            return NotFound();
        }

        // ====================================
        // 1. VALIDATE THE REQUEST
        // ====================================

        if (request == null)
        {
            return BadRequest(new
            {
                message = "Preview details are required."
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
                message = "Enter a valid three-letter currency."
            });
        }

        if (request.Lines == null ||
            request.Lines.Count == 0 ||
            request.Lines.Count > 30)
        {
            return BadRequest(new
            {
                message = "Provide between 1 and 30 items."
            });
        }

        var ids = request.Lines
            .Select(line => line.CatalogItemId)
            .ToList();

        if (ids.Any(id => id == Guid.Empty) ||
            ids.Distinct().Count() != ids.Count)
        {
            return BadRequest(new
            {
                message =
                    "Catalog item IDs must be valid and unique."
            });
        }

        foreach (var line in request.Lines)
        {
            if (line.Quantity <= 0 ||
                line.Quantity > 10000 ||
                decimal.Round(line.Quantity, 3) != line.Quantity)
            {
                return BadRequest(new
                {
                    message =
                        "Quantity must be positive, at most 10000, and have up to 3 decimal places."
                });
            }
        }

        // ====================================
        // 2. LOAD REAL CATALOG RECORDS
        // ====================================

        var catalogItems = await _db.RepairCatalogItems
            .AsNoTracking()
            .Where(item => ids.Contains(item.Id))
            .ToListAsync(cancellationToken);

        if (catalogItems.Count != ids.Count)
        {
            return BadRequest(new
            {
                message = "One or more catalog items do not exist."
            });
        }

        var catalog = catalogItems.ToDictionary(
            item => item.Id);

        // ====================================
        // 3. CALCULATE SERVER-SIDE TOTALS
        // ====================================

        decimal partsSubtotal = 0m;
        decimal laborSubtotal = 0m;

        var previewLines = new List<object>();

        try
        {
            foreach (var requestedLine in request.Lines)
            {
                var item = catalog[requestedLine.CatalogItemId];

                if (!item.IsActive)
                {
                    return BadRequest(new
                    {
                        message =
                            $"Catalog item {item.Code} is inactive."
                    });
                }

                // Only explicitly marked DEMO data
                // may enter this test-only preview.

                var demoItem =
                    item.Code.StartsWith(
                        "DEMO-",
                        StringComparison.OrdinalIgnoreCase) ||
                    (item.PriceSource?.TrimStart().StartsWith(
                        "DEMO",
                        StringComparison.OrdinalIgnoreCase) ?? false);

                if (!demoItem)
                {
                    return BadRequest(new
                    {
                        message =
                            $"Item {item.Code} is not demonstration data."
                    });
                }

                if (item.CurrencyCode != currency)
                {
                    return BadRequest(new
                    {
                        message =
                            $"Item {item.Code} has a different currency."
                    });
                }

                if (item.UnitPrice <= 0)
                {
                    return BadRequest(new
                    {
                        message =
                            $"Item {item.Code} has an invalid price."
                    });
                }

                if (item.Kind == RepairCatalogItemKind.Part &&
                    (item.UnitOfMeasure != "each" ||
                     decimal.Truncate(requestedLine.Quantity)
                        != requestedLine.Quantity))
                {
                    return BadRequest(new
                    {
                        message =
                            $"Part {item.Code} must use whole-number units."
                    });
                }

                if (item.Kind == RepairCatalogItemKind.Labor &&
                    item.UnitOfMeasure != "hour")
                {
                    return BadRequest(new
                    {
                        message =
                            $"Labor item {item.Code} must use hours."
                    });
                }

                // Prices come from PostgreSQL.
                // The browser only supplies IDs
                // and quantities.

                var lineTotal = decimal.Round(
                    checked(
                        requestedLine.Quantity * item.UnitPrice
                    ),
                    2,
                    MidpointRounding.AwayFromZero);

                if (lineTotal >= 100_000_000_000_000m)
                {
                    return BadRequest(new
                    {
                        message = "Line total is too large."
                    });
                }

                if (item.Kind == RepairCatalogItemKind.Part)
                {
                    partsSubtotal = checked(
                        partsSubtotal + lineTotal);
                }
                else
                {
                    laborSubtotal = checked(
                        laborSubtotal + lineTotal);
                }

                previewLines.Add(new
                {
                    catalogItemId = item.Id,
                    code = item.Code,
                    name = item.Name,
                    kind = item.Kind.ToString(),
                    unitOfMeasure = item.UnitOfMeasure,
                    quantity = requestedLine.Quantity,
                    unitPrice = item.UnitPrice,
                    lineTotal
                });
            }

            var totalAmount = checked(
                partsSubtotal + laborSubtotal);

            if (totalAmount >= 100_000_000_000_000m)
            {
                return BadRequest(new
                {
                    message = "Preview total is too large."
                });
            }

            // ====================================
            // 4. RETURN A NON-PERSISTED PREVIEW
            // ====================================

            return Ok(new
            {
                mode = "DEMO_PREVIEW",
                isFormalEstimate = false,
                createsDatabaseRecord = false,
                canBeUsedAsQuotation = false,
                message =
                    "Development-only calculation. Prices are fictional and unverified.",
                currencyCode = currency,
                partsSubtotal,
                laborSubtotal,
                totalAmount,
                lines = previewLines,
                calculatedAtUtc = DateTime.UtcNow
            });
        }
        catch (OverflowException)
        {
            return BadRequest(new
            {
                message =
                    "Calculation exceeds supported monetary limits."
            });
        }
    }
}
