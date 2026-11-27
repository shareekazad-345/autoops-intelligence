
using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;

namespace AutoOps.Api.Models;

public sealed class RepairEstimateLine
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid RepairEstimateId { get; set; }

    public RepairEstimate RepairEstimate { get; set; }
        = null!;

    // Link to an actual item in the parts/labor catalog.
    public Guid RepairCatalogItemId { get; set; }

    public RepairCatalogItem RepairCatalogItem { get; set; }
        = null!;

    // Historical price snapshot.
    // Changes to the catalog must not silently
    // change an estimate already created.

    [Required]
    [MaxLength(50)]
    public string ItemCode { get; set; } = "";

    [Required]
    [MaxLength(200)]
    public string ItemName { get; set; } = "";

    public RepairCatalogItemKind Kind { get; set; }

    [Required]
    [MaxLength(20)]
    public string UnitOfMeasure { get; set; } = "";

    [Precision(12, 3)]
    public decimal Quantity { get; set; }

    [Precision(14, 2)]
    public decimal UnitPrice { get; set; }

    [Precision(16, 2)]
    public decimal LineTotal { get; set; }
}
