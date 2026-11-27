
using Microsoft.AspNetCore.Authorization;
using System.ComponentModel.DataAnnotations;
using AutoOps.Api.Data;
using AutoOps.Api.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace AutoOps.Api.Controllers;

// Defines the data a client must provide
// when registering a new vehicle.
public class CreateVehicleRequest
{
    [Required]
    [MaxLength(30)]
    public string RegistrationNumber { get; set; } = string.Empty;

    [Required]
    [MaxLength(100)]
    public string Make { get; set; } = string.Empty;

    [Required]
    [MaxLength(100)]
    public string Model { get; set; } = string.Empty;

    [Range(1886, 2100)]
    public int Year { get; set; }
}

[ApiController]
[Authorize(
    Roles = "Administrator,ServiceManager,ServiceAdvisor")]
[Route("api/vehicles")]
public class VehiclesController : ControllerBase
{
    private readonly AutoOpsDbContext _dbContext;

    public VehiclesController(AutoOpsDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    // GET: api/vehicles
    [HttpGet]
    public async Task<IActionResult> GetAll()
    {
        var vehicles = await _dbContext.Vehicles
            .AsNoTracking()
            .OrderByDescending(v => v.CreatedAtUtc)
            .ToListAsync();

        return Ok(vehicles);
    }

    // GET: api/vehicles/{id}
    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id)
    {
        var vehicle = await _dbContext.Vehicles
            .AsNoTracking()
            .FirstOrDefaultAsync(v => v.Id == id);

        if (vehicle == null)
        {
            return NotFound(new
            {
                message = "Vehicle not found."
            });
        }

        return Ok(vehicle);
    }

    // POST: api/vehicles
    [HttpPost]
    public async Task<IActionResult> Create(
        [FromBody] CreateVehicleRequest request)
    {
        var registration = request.RegistrationNumber.Trim()
            .ToUpperInvariant();

        var make = request.Make.Trim();
        var model = request.Model.Trim();

        if (string.IsNullOrWhiteSpace(registration) ||
            string.IsNullOrWhiteSpace(make) ||
            string.IsNullOrWhiteSpace(model))
        {
            return BadRequest(new
            {
                message = "Vehicle details cannot be blank."
            });
        }

        var vehicle = new Vehicle
        {
            RegistrationNumber = registration,
            Make = make,
            Model = model,
            Year = request.Year,
            CreatedAtUtc = DateTime.UtcNow
        };

        _dbContext.Vehicles.Add(vehicle);

        try
        {
            await _dbContext.SaveChangesAsync();
        }
        catch (DbUpdateException ex)
            when (ex.InnerException is PostgresException pg &&
                  pg.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            return Conflict(new
            {
                message = "This registration number already exists."
            });
        }

        return CreatedAtAction(
            nameof(GetById),
            new { id = vehicle.Id },
            vehicle
        );
    }
}
