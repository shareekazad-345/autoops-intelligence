
using System.Text.RegularExpressions;

using AutoOps.Api.Data;
using AutoOps.Api.Models;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

using Npgsql;

namespace AutoOps.Api.Controllers;

// ============================================
// REQUEST MODEL
// ============================================

public sealed class CreateRepairCatalogItemRequest
{
    public string Code { get; set; } = "";

    public string Name { get; set; } = "";

    public string Description { get; set; } = "";

    // Part or Labor
    public string Kind { get; set; } = "";

    // Each for parts, hour for labor.
    public string UnitOfMeasure { get; set; } = "";

    public decimal UnitPrice { get; set; }

    // LKR, AED, USD, etc.
    public string CurrencyCode { get; set; } = "";

    // Actual workshop quote or verified price source.
    public string PriceSource { get; set; } = "";
}

// ============================================
// REAL WORKSHOP REPAIR CATALOG API
// ============================================

[ApiController]
[Route("api/repair-catalog")]
[Authorize(
    Roles = "Administrator,ServiceManager,ServiceAdvisor")]
public sealed class RepairCatalogController : ControllerBase
{
    private readonly AutoOpsDbContext _db;

    public RepairCatalogController(AutoOpsDbContext db)
    {
        _db = db;
    }

    // ========================================
    // GET ALL ACTIVE CATALOG ITEMS
    // ========================================

    [HttpGet]
    public async Task<IActionResult> GetCatalog(
        CancellationToken cancellationToken)
    {
        var items = await _db.RepairCatalogItems
            .AsNoTracking()
            .Where(item => item.IsActive)
            .OrderBy(item => item.Kind)
            .ThenBy(item => item.Code)
            .ToListAsync(cancellationToken);

        return Ok(items.Select(item => new
        {
            id = item.Id,
            code = item.Code,
            name = item.Name,
            description = item.Description,
            kind = item.Kind.ToString(),
            unitOfMeasure = item.UnitOfMeasure,
            unitPrice = item.UnitPrice,
            currencyCode = item.CurrencyCode,
            priceSource = item.PriceSource,
            priceVerifiedAtUtc = item.PriceVerifiedAtUtc,
            isActive = item.IsActive
        }));
    }

    // ========================================
    // CREATE A NEW PART OR LABOR RATE
    // ========================================

    [HttpPost]
    [Authorize(Roles = "Administrator,ServiceManager")]
    public async Task<IActionResult> CreateCatalogItem(
        [FromBody] CreateRepairCatalogItemRequest request,
        CancellationToken cancellationToken)
    {
        // Prices must come from authorized staff.
        // Never use AI-generated prices as source data.

        if (request == null)
        {
            return BadRequest(new
            {
                message = "Catalog item details are required."
            });
        }

        // ====================================
        // NORMALIZE INPUT
        // ====================================

        var code = (request.Code ?? "")
            .Trim()
            .ToUpperInvariant();

        var name = (request.Name ?? "").Trim();

        var description =
            (request.Description ?? "").Trim();

        var kindText = (request.Kind ?? "").Trim();

        var unit = (request.UnitOfMeasure ?? "")
            .Trim()
            .ToLowerInvariant();

        var currency = (request.CurrencyCode ?? "")
            .Trim()
            .ToUpperInvariant();

        var priceSource =
            (request.PriceSource ?? "").Trim();

        // ====================================
        // VALIDATE ITEM CODE
        // ====================================

        if (!Regex.IsMatch(
            code,
            @"\A[A-Z0-9][A-Z0-9_-]{0,49}\z"))
        {
            return BadRequest(new
            {
                message =
                    "Item code must contain 1 to 50 letters, numbers, hyphens or underscores."
            });
        }

        // ====================================
        // VALIDATE ITEM NAME
        // ====================================

        if (name.Length < 2 || name.Length > 200)
        {
            return BadRequest(new
            {
                message =
                    "Item name must contain 2 to 200 characters."
            });
        }

        if (description.Length > 1000)
        {
            return BadRequest(new
            {
                message =
                    "Description cannot exceed 1000 characters."
            });
        }

        // ====================================
        // VALIDATE PART OR LABOR
        // ====================================

        RepairCatalogItemKind kind;

        if (kindText.Equals(
            "Part", StringComparison.OrdinalIgnoreCase))
        {
            kind = RepairCatalogItemKind.Part;
        }
        else if (kindText.Equals(
            "Labor", StringComparison.OrdinalIgnoreCase))
        {
            kind = RepairCatalogItemKind.Labor;
        }
        else
        {
            return BadRequest(new
            {
                message = "Kind must be Part or Labor."
            });
        }

        // Keep calculation units consistent.
        // We can extend supported units in a later version.

        if (kind == RepairCatalogItemKind.Part &&
            unit != "each")
        {
            return BadRequest(new
            {
                message =
                    "Parts currently require the unit 'each'."
            });
        }

        if (kind == RepairCatalogItemKind.Labor &&
            unit != "hour")
        {
            return BadRequest(new
            {
                message =
                    "Labor currently requires the unit 'hour'."
            });
        }

        // ====================================
        // VALIDATE PRICE AND CURRENCY
        // ====================================

        if (request.UnitPrice <= 0 ||
            request.UnitPrice >= 1_000_000_000_000m)
        {
            return BadRequest(new
            {
                message =
                    "Enter a positive unit price within the supported monetary range."
            });
        }

        // Database stores two decimal places.
        // Reject extra precision instead of silently
        // rounding prices supplied by staff.

        if (decimal.Round(request.UnitPrice, 2)
            != request.UnitPrice)
        {
            return BadRequest(new
            {
                message =
                    "Unit price cannot have more than two decimal places."
            });
        }

        if (!Regex.IsMatch(
            currency,
            @"\A[A-Z]{3}\z"))
        {
            return BadRequest(new
            {
                message =
                    "Currency must be a three-letter code such as LKR, AED or USD."
            });
        }

        // ====================================
        // REQUIRE A PRICE SOURCE
        // ====================================

        if (priceSource.Length < 5 ||
            priceSource.Length > 300)
        {
            return BadRequest(new
            {
                message =
                    "Provide a price source containing 5 to 300 characters."
            });
        }

        // ====================================
        // PREVENT DUPLICATE CATALOG CODES
        // ====================================

        var exists = await _db.RepairCatalogItems
            .AsNoTracking()
            .AnyAsync(
                item => item.Code == code,
                cancellationToken);

        if (exists)
        {
            return Conflict(new
            {
                message =
                    "A catalog item with this code already exists."
            });
        }

        // ====================================
        // SAVE REAL CATALOG DATA
        // ====================================

        var now = DateTime.UtcNow;

        var item = new RepairCatalogItem
        {
            Id = Guid.NewGuid(),
            Code = code,
            Name = name,
            Description = description,
            Kind = kind,
            UnitOfMeasure = unit,
            UnitPrice = request.UnitPrice,
            CurrencyCode = currency,
            PriceSource = priceSource,
            PriceVerifiedAtUtc = null,
            IsActive = true,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };

        _db.RepairCatalogItems.Add(item);

        try
        {
            await _db.SaveChangesAsync(
                cancellationToken);
        }
        catch (DbUpdateException exception)
            when (
                exception.InnerException is PostgresException
                {
                    SqlState: PostgresErrorCodes.UniqueViolation
                })
        {
            // Handles simultaneous creation attempts.
            return Conflict(new
            {
                message =
                    "A catalog item with this code already exists."
            });
        }

        // ====================================
        // RETURN THE SAVED ITEM
        // ====================================

        return StatusCode(201, new
        {
            message = "Repair catalog item created.",
            item = new
            {
                id = item.Id,
                code = item.Code,
                name = item.Name,
                description = item.Description,
                kind = item.Kind.ToString(),
                unitOfMeasure = item.UnitOfMeasure,
                unitPrice = item.UnitPrice,
                currencyCode = item.CurrencyCode,
                priceSource = item.PriceSource,
                priceVerifiedAtUtc = item.PriceVerifiedAtUtc,
                isActive = item.IsActive
            }
        });
    }
}
