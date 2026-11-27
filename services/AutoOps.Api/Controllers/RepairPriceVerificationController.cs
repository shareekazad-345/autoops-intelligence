
using System.Data;
using System.Security.Claims;

using AutoOps.Api.Data;
using AutoOps.Api.Models;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

using Npgsql;

namespace AutoOps.Api.Controllers;

// ============================================
// PRICE VERIFICATION REQUEST
// ============================================

public sealed class SavePriceVerificationRequest
{
    // "Verified" or "Revoked"
    public string Action { get; set; } = "";

    // Supplier quotation, invoice or rate-sheet ID.
    public string EvidenceReference { get; set; } = "";

    // Human explanation.
    public string Notes { get; set; } = "";

    // The reviewer confirms having checked the source.
    public bool ConfirmedEvidenceReviewed { get; set; }
}

// ============================================
// SECURE PRICE VERIFICATION CONTROLLER
// ============================================

[ApiController]
[Route("api/repair-catalog")]
[Authorize(Roles = "Administrator,ServiceManager")]
public sealed class RepairPriceVerificationController
    : ControllerBase
{
    private readonly AutoOpsDbContext _db;

    public RepairPriceVerificationController(
        AutoOpsDbContext db)
    {
        _db = db;
    }

    // ========================================
    // GET PRICE VERIFICATION HISTORY
    // ========================================

    [HttpGet("{itemId:guid}/verification/history")]
    public async Task<IActionResult> GetHistory(
        Guid itemId,
        CancellationToken cancellationToken)
    {
        var item = await _db.RepairCatalogItems
            .AsNoTracking()
            .FirstOrDefaultAsync(
                x => x.Id == itemId,
                cancellationToken);

        if (item == null)
        {
            return NotFound(new
            {
                message = "Catalog item not found."
            });
        }

        var records = await _db
            .RepairPriceVerificationRecords
            .AsNoTracking()
            .Where(x => x.RepairCatalogItemId == itemId)
            .OrderByDescending(x => x.CreatedAtUtc)
            .ThenByDescending(x => x.Id)
            .Take(50)
            .ToListAsync(cancellationToken);

        return Ok(new
        {
            catalogItemId = item.Id,
            catalogCode = item.Code,
            isVerified = item.PriceVerifiedAtUtc.HasValue,
            priceVerifiedAtUtc = item.PriceVerifiedAtUtc,
            records = records.Select(x => new
            {
                id = x.Id,
                action = x.Action.ToString(),
                performedByUserId = x.PerformedByUserId,
                evidenceReference = x.EvidenceReference,
                notes = x.Notes,
                unitPriceSnapshot = x.UnitPriceSnapshot,
                currencyCodeSnapshot = x.CurrencyCodeSnapshot,
                priceSourceSnapshot = x.PriceSourceSnapshot,
                createdAtUtc = x.CreatedAtUtc
            })
        });
    }

    // ========================================
    // VERIFY OR REVOKE A CATALOG PRICE
    // ========================================

    [HttpPost("{itemId:guid}/verification")]
    public async Task<IActionResult> SaveVerification(
        Guid itemId,
        [FromBody] SavePriceVerificationRequest request,
        CancellationToken cancellationToken)
    {
        // ------------------------------------
        // 1. IDENTIFY THE AUTHENTICATED USER
        // ------------------------------------

        var rawUserId = User.FindFirstValue(
            ClaimTypes.NameIdentifier);

        if (!Guid.TryParse(rawUserId, out var userId))
        {
            return Unauthorized(new
            {
                message = "A valid user session is required."
            });
        }

        if (request == null)
        {
            return BadRequest(new
            {
                message = "Verification details are required."
            });
        }

        // ------------------------------------
        // 2. VALIDATE THE ACTION
        // ------------------------------------

        RepairPriceVerificationAction action;

        if (string.Equals(
            request.Action?.Trim(),
            "Verified",
            StringComparison.OrdinalIgnoreCase))
        {
            action = RepairPriceVerificationAction.Verified;
        }
        else if (string.Equals(
            request.Action?.Trim(),
            "Revoked",
            StringComparison.OrdinalIgnoreCase))
        {
            action = RepairPriceVerificationAction.Revoked;
        }
        else
        {
            return BadRequest(new
            {
                message = "Action must be Verified or Revoked."
            });
        }

        // ------------------------------------
        // 3. VALIDATE SUPPORTING INFORMATION
        // ------------------------------------

        var evidenceReference =
            request.EvidenceReference?.Trim() ?? "";

        var notes =
            request.Notes?.Trim() ?? "";

        if (evidenceReference.Length < 8 ||
            evidenceReference.Length > 300)
        {
            return BadRequest(new
            {
                message =
                    "Evidence reference must contain 8 to 300 characters."
            });
        }

        if (notes.Length < 10 ||
            notes.Length > 1000)
        {
            return BadRequest(new
            {
                message =
                    "Review notes must contain 10 to 1000 characters."
            });
        }

        if (action == RepairPriceVerificationAction.Verified &&
            !request.ConfirmedEvidenceReviewed)
        {
            return BadRequest(new
            {
                message =
                    "Confirm that you reviewed the source evidence before verification."
            });
        }

        // ------------------------------------
        // 4. ATOMIC DATABASE TRANSACTION
        // ------------------------------------

        try
        {
            await using var transaction =
                await _db.Database.BeginTransactionAsync(
                    IsolationLevel.Serializable,
                    cancellationToken);

            var item = await _db.RepairCatalogItems
                .FirstOrDefaultAsync(
                    x => x.Id == itemId,
                    cancellationToken);

            if (item == null)
            {
                return NotFound(new
                {
                    message = "Catalog item not found."
                });
            }

            if (!item.IsActive)
            {
                return Conflict(new
                {
                    message =
                        "Inactive catalog items cannot be verified or changed."
                });
            }

            // --------------------------------
            // 5. BLOCK DEMONSTRATION PRICES
            // --------------------------------

            var source = item.PriceSource?.Trim() ?? "";

            var isDemo =
                item.Code.StartsWith(
                    "DEMO-",
                    StringComparison.OrdinalIgnoreCase) ||
                source.StartsWith(
                    "DEMO",
                    StringComparison.OrdinalIgnoreCase) ||
                source.Equals(
                    "Development test data",
                    StringComparison.OrdinalIgnoreCase);

            if (action == RepairPriceVerificationAction.Verified)
            {
                if (isDemo)
                {
                    return Conflict(new
                    {
                        message =
                            "Demonstration pricing cannot be verified as a genuine workshop price."
                    });
                }

                // Ensure the catalog price is usable.

                if (item.UnitPrice <= 0 ||
                    string.IsNullOrWhiteSpace(item.PriceSource))
                {
                    return Conflict(new
                    {
                        message =
                            "The catalog item requires a positive price and a genuine source reference."
                    });
                }

                // Prevent repeated verification
                // without an explicit revocation.

                if (item.PriceVerifiedAtUtc.HasValue)
                {
                    return Conflict(new
                    {
                        message =
                            "This price is already verified. Revoke the existing verification before verifying again."
                    });
                }
            }
            else
            {
                // Revocation is allowed for an already
                // verified item, including a mistakenly
                // verified demonstration item.

                if (!item.PriceVerifiedAtUtc.HasValue)
                {
                    return Conflict(new
                    {
                        message =
                            "This catalog price is already unverified."
                    });
                }
            }

            // --------------------------------
            // 6. UPDATE THE PRICE STATUS
            // --------------------------------

            var now = DateTime.UtcNow;

            if (action == RepairPriceVerificationAction.Verified)
            {
                item.PriceVerifiedAtUtc = now;
            }
            else
            {
                item.PriceVerifiedAtUtc = null;
            }

            item.UpdatedAtUtc = now;

            // --------------------------------
            // 7. CREATE PERMANENT AUDIT RECORD
            // --------------------------------

            var record = new RepairPriceVerificationRecord
            {
                Id = Guid.NewGuid(),
                RepairCatalogItemId = item.Id,
                PerformedByUserId = userId,
                Action = action,
                EvidenceReference = evidenceReference,
                Notes = notes,
                UnitPriceSnapshot = item.UnitPrice,
                CurrencyCodeSnapshot = item.CurrencyCode,
                PriceSourceSnapshot = item.PriceSource,
                CreatedAtUtc = now
            };

            _db.RepairPriceVerificationRecords.Add(record);

            // Both the catalog status and audit entry
            // are committed together.

            await _db.SaveChangesAsync(cancellationToken);

            await transaction.CommitAsync(cancellationToken);

            return Ok(new
            {
                message =
                    action == RepairPriceVerificationAction.Verified
                        ? "Catalog price verification recorded."
                        : "Catalog price verification revoked.",

                catalogItemId = item.Id,
                catalogCode = item.Code,
                action = action.ToString(),
                isVerified = item.PriceVerifiedAtUtc.HasValue,
                priceVerifiedAtUtc = item.PriceVerifiedAtUtc,
                verificationRecordId = record.Id,
                performedByUserId = userId,
                createdAtUtc = now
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
                    "The catalog item changed during verification. Refresh and retry."
            });
        }
        catch (DbUpdateException exception)
            when (
                exception.InnerException is PostgresException pg &&
                pg.SqlState ==
                PostgresErrorCodes.SerializationFailure)
        {
            return Conflict(new
            {
                message =
                    "Concurrent changes prevented verification. Refresh and retry."
            });
        }
    }
}
