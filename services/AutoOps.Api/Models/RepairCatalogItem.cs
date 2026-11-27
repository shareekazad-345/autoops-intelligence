
using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;

namespace AutoOps.Api.Models;

// Represents either a vehicle part or labor service.
public enum RepairCatalogItemKind
{
    Part = 1,
    Labor = 2
}

public sealed class RepairCatalogItem
{
    public Guid Id { get; set; } = Guid.NewGuid();

    [Required]
    [MaxLength(50)]
    public string Code { get; set; } = "";

    [Required]
    [MaxLength(200)]
    public string Name { get; set; } = "";

    [MaxLength(1000)]
    public string Description { get; set; } = "";

    public RepairCatalogItemKind Kind { get; set; }

    // Examples: each, hour
    [Required]
    [MaxLength(20)]
    public string UnitOfMeasure { get; set; } = "";

    [Precision(14, 2)]
    public decimal UnitPrice { get; set; }

    // ISO currency code: LKR, AED, USD, etc.
    [Required]
    [MaxLength(3)]
    public string CurrencyCode { get; set; } = "";

    // Where the price came from.
    [MaxLength(300)]
    public string? PriceSource { get; set; }

    public DateTime? PriceVerifiedAtUtc { get; set; }

    public bool IsActive { get; set; } = true;

    public DateTime CreatedAtUtc { get; set; } =
        DateTime.UtcNow;

    public DateTime UpdatedAtUtc { get; set; } =
        DateTime.UtcNow;
}
