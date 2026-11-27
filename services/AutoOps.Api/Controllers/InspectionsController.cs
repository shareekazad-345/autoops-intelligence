
using System.ComponentModel.DataAnnotations;

using AutoOps.Api.Data;
using AutoOps.Api.Models;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AutoOps.Api.Controllers;

// ========================================
// REQUEST DTO
// ========================================

// Data submitted by the frontend.
// The frontend cannot choose the creator
// or approve its own inspection.

public sealed class CreateInspectionRequest
{
    public Guid VehicleId { get; set; }

    [Required]
    [StringLength(100, MinimumLength = 3)]
    public string DamageArea { get; set; } = string.Empty;

    [Required]
    [StringLength(2000, MinimumLength = 10)]
    public string Description { get; set; } = string.Empty;
}

// ========================================
// RESPONSE DTO
// ========================================

public sealed record InspectionResponse(
    Guid Id,
    Guid VehicleId,
    string RegistrationNumber,
    string VehicleMake,
    string VehicleModel,
    string DamageArea,
    string Description,
    string Status,
    Guid CreatedByUserId,
    string CreatedByDisplayName,
    DateTime CreatedAtUtc
);

// ========================================
// INSPECTION CONTROLLER
// ========================================

[ApiController]
[Route("api/inspections")]
[Authorize(
    Roles = "Administrator,ServiceManager,ServiceAdvisor")]
public class InspectionsController : ControllerBase
{
    private readonly AutoOpsDbContext _database;

    private readonly UserManager<ApplicationUser> _users;

    public InspectionsController(
        AutoOpsDbContext database,
        UserManager<ApplicationUser> users)
    {
        _database = database;
        _users = users;
    }

    // ====================================
    // GET /api/inspections
    // ====================================

    [HttpGet]
    public async Task<IActionResult> GetAll()
    {
        // Read-only database query.
        // Include vehicle and creator information.

        var reports = await _database.InspectionReports
            .AsNoTracking()
            .Include(r => r.Vehicle)
            .Include(r => r.CreatedByUser)
            .OrderByDescending(r => r.CreatedAtUtc)
            .Take(100)
            .ToListAsync();

        var result = reports
            .Select(ToResponse)
            .ToList();

        return Ok(result);
    }

    // ====================================
    // GET /api/inspections/{id}
    // ====================================

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id)
    {
        var report = await _database.InspectionReports
            .AsNoTracking()
            .Include(r => r.Vehicle)
            .Include(r => r.CreatedByUser)
            .FirstOrDefaultAsync(r => r.Id == id);

        if (report == null)
        {
            return NotFound(new
            {
                message = "Inspection report not found."
            });
        }

        return Ok(ToResponse(report));
    }

    // ====================================
    // POST /api/inspections
    // ====================================

    [HttpPost]
    public async Task<IActionResult> Create(
        [FromBody] CreateInspectionRequest request)
    {
        // Validate the referenced vehicle.
        if (request.VehicleId == Guid.Empty)
        {
            return BadRequest(new
            {
                message = "A valid vehicle is required."
            });
        }

        // Reject whitespace-only descriptions.
        if (string.IsNullOrWhiteSpace(request.DamageArea) ||
            string.IsNullOrWhiteSpace(request.Description))
        {
            return BadRequest(new
            {
                message = "Damage area and description are required."
            });
        }

        var damageArea = request.DamageArea.Trim();
        var description = request.Description.Trim();

        if (damageArea.Length < 3 ||
            description.Length < 10)
        {
            return BadRequest(new
            {
                message = "Please provide sufficient damage details."
            });
        }

        // Check the vehicle exists in PostgreSQL.
        var vehicle = await _database.Vehicles
            .AsNoTracking()
            .FirstOrDefaultAsync(
                v => v.Id == request.VehicleId);

        if (vehicle == null)
        {
            return NotFound(new
            {
                message = "The selected vehicle does not exist."
            });
        }

        // IMPORTANT:
        // Get the creator from the authenticated
        // ASP.NET Core Identity session.
        // Never trust a creator ID from the frontend.
        var currentUser = await _users.GetUserAsync(User);

        if (currentUser == null)
        {
            return Unauthorized();
        }

        // Create a new inspection report.
        var report = new InspectionReport
        {
            Id = Guid.NewGuid(),

            VehicleId = vehicle.Id,

            CreatedByUserId = currentUser.Id,

            DamageArea = damageArea,

            Description = description,

            // Every new report starts as Submitted.
            // Only a future authorized review workflow
            // may change this status.
            Status = InspectionStatus.Submitted,

            CreatedAtUtc = DateTime.UtcNow
        };

        // Save the inspection to PostgreSQL.
        _database.InspectionReports.Add(report);

        await _database.SaveChangesAsync();

        // Return the created report.
        var response = new InspectionResponse(
            report.Id,
            vehicle.Id,
            vehicle.RegistrationNumber,
            vehicle.Make,
            vehicle.Model,
            report.DamageArea,
            report.Description,
            report.Status.ToString(),
            currentUser.Id,
            currentUser.DisplayName,
            report.CreatedAtUtc
        );

        return CreatedAtAction(
            nameof(GetById),
            new { id = report.Id },
            response
        );
    }

    // ====================================
    // MAP DATABASE ENTITY TO API RESPONSE
    // ====================================

    private static InspectionResponse ToResponse(
        InspectionReport report)
    {
        return new InspectionResponse(
            report.Id,
            report.VehicleId,
            report.Vehicle.RegistrationNumber,
            report.Vehicle.Make,
            report.Vehicle.Model,
            report.DamageArea,
            report.Description,
            report.Status.ToString(),
            report.CreatedByUserId,
            report.CreatedByUser.DisplayName,
            report.CreatedAtUtc
        );
    }
}
