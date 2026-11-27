
using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;

namespace AutoOps.Api.Models;

// ============================================
// PRICE VERIFICATION ACTIONS
// ============================================

public enum RepairPriceVerificationAction
{
    Verified = 1,
    Revoked = 2
}

// ============================================
// PRICE VERIFICATION AUDIT RECORD
// ============================================

public sealed class RepairPriceVerificationRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();

    // Catalog item being reviewed.
    public Guid RepairCatalogItemId { get; set; }

    public RepairCatalogItem RepairCatalogItem { get; set; }
        = null!;

    // Authenticated staff member performing the action.
    public Guid PerformedByUserId { get; set; }

    public ApplicationUser PerformedByUser { get; set; }
        = null!;

    public RepairPriceVerificationAction Action { get; set; }

    // A quotation, invoice, or workshop rate-sheet reference.
    [Required]
    [MaxLength(300)]
    public string EvidenceReference { get; set; } = "";

    [Required]
    [MaxLength(1000)]
    public string Notes { get; set; } = "";

    // Snapshot of the catalog value at decision time.
    [Precision(14, 2)]
    public decimal UnitPriceSnapshot { get; set; }

    [Required]
    [MaxLength(3)]
    public string CurrencyCodeSnapshot { get; set; } = "";

    [MaxLength(300)]
    public string? PriceSourceSnapshot { get; set; }

    public DateTime CreatedAtUtc { get; set; } =
        DateTime.UtcNow;
}
