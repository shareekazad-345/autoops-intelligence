
using System.Data;
using System.Security.Claims;

using AutoOps.Api.Data;
using AutoOps.Api.Models;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AutoOps.Api.Controllers;

// ============================================
// AUTOOPS INTELLIGENCE
// WORKSHOP SCHEDULING CONTROLLER
// ============================================
//
// Supports:
//
// 1. Technician registration
// 2. Technician listing
// 3. Technician unavailable periods
// 4. Real repair appointment conflicts
// 5. Calendar availability checks
// 6. Conflict-protected time blocks
// 7. Time-block cancellation
//
// ============================================


// ============================================
// REQUEST MODELS
// ============================================

public sealed record CreateTechnicianRequest(
    string FullName,
    string Specialty
);

public sealed record CreateTimeBlockRequest(
    Guid TechnicianId,
    DateTime StartsAtUtc,
    DateTime EndsAtUtc,
    string Reason
);


// ============================================
// WORKSHOP SCHEDULING API
// ============================================

[ApiController]
[Route("api/workshop")]
[Authorize(
    Roles = "Administrator,ServiceManager,ServiceAdvisor")]
public sealed class WorkshopSchedulingController
    : ControllerBase
{
    private readonly AutoOpsDbContext _db;

    public WorkshopSchedulingController(
        AutoOpsDbContext db)
    {
        _db = db;
    }


    // ========================================
    // 1. GET ALL TECHNICIANS
    // ========================================

    [HttpGet("technicians")]
    public async Task<IActionResult> GetTechnicians(
        CancellationToken cancellationToken)
    {
        var technicians =
            await _db.WorkshopTechnicians
                .AsNoTracking()
                .OrderBy(x => x.FullName)
                .Select(x => new
                {
                    x.Id,
                    x.FullName,
                    x.Specialty,
                    x.IsActive,
                    x.CreatedAtUtc
                })
                .ToListAsync(cancellationToken);

        return Ok(technicians);
    }


    // ========================================
    // 2. REGISTER A TECHNICIAN
    // ========================================

    [HttpPost("technicians")]
    [Authorize(
        Roles = "Administrator,ServiceManager")]
    public async Task<IActionResult> CreateTechnician(
        [FromBody] CreateTechnicianRequest request,
        CancellationToken cancellationToken)
    {
        var name = request.FullName?.Trim() ?? "";

        var specialty = request.Specialty?.Trim() ?? "";

        if (name.Length is < 2 or > 150)
        {
            return BadRequest(new
            {
                message =
                    "Technician name must contain 2–150 characters."
            });
        }

        if (specialty.Length is < 2 or > 100)
        {
            return BadRequest(new
            {
                message =
                    "Specialty must contain 2–100 characters."
            });
        }

        var technician = new WorkshopTechnician
        {
            Id = Guid.NewGuid(),

            FullName = name,

            Specialty = specialty,

            IsActive = true,

            CreatedAtUtc = DateTime.UtcNow
        };

        _db.WorkshopTechnicians.Add(technician);

        await _db.SaveChangesAsync(
            cancellationToken);

        return Ok(new
        {
            technician.Id,
            technician.FullName,
            technician.Specialty,
            technician.IsActive,
            technician.CreatedAtUtc
        });
    }


    // ========================================
    // 3. GET TECHNICIAN TIME BLOCKS
    // ========================================

    [HttpGet("blocks")]
    public async Task<IActionResult> GetBlocks(
        [FromQuery] Guid technicianId,
        CancellationToken cancellationToken)
    {
        if (technicianId == Guid.Empty)
        {
            return BadRequest(new
            {
                message = "Technician ID is required."
            });
        }

        var technicianExists =
            await _db.WorkshopTechnicians
                .AsNoTracking()
                .AnyAsync(
                    x => x.Id == technicianId,
                    cancellationToken);

        if (!technicianExists)
        {
            return NotFound(new
            {
                message = "Technician not found."
            });
        }

        var blocks =
            await _db.WorkshopTimeBlocks
                .AsNoTracking()
                .Where(x =>
                    x.TechnicianId == technicianId)
                .OrderByDescending(
                    x => x.StartsAtUtc)
                .Take(100)
                .Select(x => new
                {
                    x.Id,
                    x.TechnicianId,
                    x.StartsAtUtc,
                    x.EndsAtUtc,
                    x.Reason,
                    x.CreatedByUserId,
                    x.CreatedAtUtc,
                    x.CancelledAtUtc
                })
                .ToListAsync(cancellationToken);

        return Ok(blocks);
    }


    // ========================================
    // 4. CHECK TECHNICIAN AVAILABILITY
    // ========================================

    [HttpGet("availability")]
    public async Task<IActionResult> CheckAvailability(
        [FromQuery] Guid technicianId,
        [FromQuery] DateTime startsAtUtc,
        [FromQuery] DateTime endsAtUtc,
        CancellationToken cancellationToken)
    {
        // ------------------------------------
        // VALIDATE REQUEST
        // ------------------------------------

        if (technicianId == Guid.Empty ||
            !ValidInterval(
                startsAtUtc,
                endsAtUtc))
        {
            return BadRequest(new
            {
                message =
                    "Supply a valid technician ID and future UTC time interval."
            });
        }

        // ------------------------------------
        // CHECK TECHNICIAN
        // ------------------------------------

        var technician =
            await _db.WorkshopTechnicians
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    x => x.Id == technicianId,
                    cancellationToken);

        if (technician == null)
        {
            return NotFound(new
            {
                message = "Technician not found."
            });
        }

        // ------------------------------------
        // CHECK UNAVAILABLE TIME BLOCKS
        // ------------------------------------

        var hasTimeBlockConflict =
            await _db.WorkshopTimeBlocks
                .AsNoTracking()
                .AnyAsync(
                    x =>
                        x.TechnicianId ==
                            technicianId &&

                        x.CancelledAtUtc == null &&

                        x.StartsAtUtc <
                            endsAtUtc &&

                        x.EndsAtUtc >
                            startsAtUtc,

                    cancellationToken);

        // ------------------------------------
        // NEW: CHECK REAL REPAIR APPOINTMENTS
        // ------------------------------------

        var hasAppointmentConflict =
            await _db.RepairAppointments
                .AsNoTracking()
                .AnyAsync(
                    x =>
                        x.TechnicianId ==
                            technicianId &&

                        x.Status ==
                            RepairAppointmentStatus.Confirmed &&

                        x.CancelledAtUtc == null &&

                        x.StartsAtUtc <
                            endsAtUtc &&

                        x.EndsAtUtc >
                            startsAtUtc,

                    cancellationToken);

        // ------------------------------------
        // CALCULATE AVAILABILITY
        // ------------------------------------

        var isAvailable =
            technician.IsActive &&
            !hasTimeBlockConflict &&
            !hasAppointmentConflict;

        string reason;

        if (!technician.IsActive)
        {
            reason = "Technician is inactive.";
        }
        else if (hasTimeBlockConflict)
        {
            reason =
                "Technician has an overlapping unavailable period.";
        }
        else if (hasAppointmentConflict)
        {
            reason =
                "Technician has an overlapping confirmed repair appointment.";
        }
        else
        {
            reason =
                "No conflicting time block or repair appointment found.";
        }

        // ------------------------------------
        // RETURN RESULT
        // ------------------------------------

        return Ok(new
        {
            technicianId,

            technicianName = technician.FullName,

            technicianSpecialty =
                technician.Specialty,

            startsAtUtc,

            endsAtUtc,

            isAvailable,

            hasTimeBlockConflict,

            hasAppointmentConflict,

            reason
        });
    }


    // ========================================
    // 5. CREATE TECHNICIAN TIME BLOCK
    // ========================================

    [HttpPost("blocks")]
    [Authorize(
        Roles = "Administrator,ServiceManager")]
    public async Task<IActionResult> CreateBlock(
        [FromBody] CreateTimeBlockRequest request,
        CancellationToken cancellationToken)
    {
        // ------------------------------------
        // VALIDATE TECHNICIAN AND DATES
        // ------------------------------------

        if (request.TechnicianId == Guid.Empty ||
            !ValidInterval(
                request.StartsAtUtc,
                request.EndsAtUtc))
        {
            return BadRequest(new
            {
                message =
                    "Invalid technician ID or UTC time interval."
            });
        }

        // ------------------------------------
        // VALIDATE REASON
        // ------------------------------------

        var reason =
            request.Reason?.Trim() ?? "";

        if (reason.Length is < 5 or > 500)
        {
            return BadRequest(new
            {
                message =
                    "Reason must contain 5–500 characters."
            });
        }

        // ------------------------------------
        // GET AUTHENTICATED STAFF USER
        // ------------------------------------

        var userIdText =
            User.FindFirstValue(
                ClaimTypes.NameIdentifier);

        if (!Guid.TryParse(
            userIdText,
            out var userId))
        {
            return Unauthorized();
        }

        // ------------------------------------
        // START DATABASE TRANSACTION
        // ------------------------------------

        await using var transaction =
            await _db.Database.BeginTransactionAsync(
                IsolationLevel.ReadCommitted,
                cancellationToken);

        // ------------------------------------
        // LOCK TECHNICIAN RECORD
        // ------------------------------------

        // Both this endpoint and the repair
        // appointment creation endpoint
        // lock the same technician row.
        //
        // This serializes competing booking
        // requests passing through these APIs.

        var technicians =
            await _db.WorkshopTechnicians
                .FromSqlInterpolated(
                    $"""
                    SELECT *
                    FROM workshop_technicians
                    WHERE "Id" = {request.TechnicianId}
                    FOR UPDATE
                    """)
                .AsNoTracking()
                .ToListAsync(cancellationToken);

        var technician =
            technicians.FirstOrDefault();

        if (technician == null)
        {
            return NotFound(new
            {
                message = "Technician not found."
            });
        }

        if (!technician.IsActive)
        {
            return Conflict(new
            {
                message =
                    "Cannot block time for an inactive technician."
            });
        }

        // ------------------------------------
        // CHECK EXISTING TIME BLOCKS
        // ------------------------------------

        var existingBlockConflict =
            await _db.WorkshopTimeBlocks
                .AnyAsync(
                    x =>
                        x.TechnicianId ==
                            request.TechnicianId &&

                        x.CancelledAtUtc == null &&

                        x.StartsAtUtc <
                            request.EndsAtUtc &&

                        x.EndsAtUtc >
                            request.StartsAtUtc,

                    cancellationToken);

        if (existingBlockConflict)
        {
            return Conflict(new
            {
                message =
                    "This technician already has a conflicting unavailable period."
            });
        }

        // ------------------------------------
        // NEW: CHECK REPAIR APPOINTMENTS
        // ------------------------------------

        // An unavailable period must not
        // overlap an already confirmed repair.

        var appointmentConflict =
            await _db.RepairAppointments
                .AnyAsync(
                    x =>
                        x.TechnicianId ==
                            request.TechnicianId &&

                        x.Status ==
                            RepairAppointmentStatus.Confirmed &&

                        x.CancelledAtUtc == null &&

                        x.StartsAtUtc <
                            request.EndsAtUtc &&

                        x.EndsAtUtc >
                            request.StartsAtUtc,

                    cancellationToken);

        if (appointmentConflict)
        {
            return Conflict(new
            {
                message =
                    "Cannot block this time because the technician has a confirmed repair appointment."
            });
        }

        // ------------------------------------
        // CREATE TIME BLOCK
        // ------------------------------------

        var block = new WorkshopTimeBlock
        {
            Id = Guid.NewGuid(),

            TechnicianId =
                request.TechnicianId,

            StartsAtUtc =
                request.StartsAtUtc,

            EndsAtUtc =
                request.EndsAtUtc,

            Reason = reason,

            CreatedByUserId = userId,

            CreatedAtUtc = DateTime.UtcNow
        };

        _db.WorkshopTimeBlocks.Add(block);

        await _db.SaveChangesAsync(
            cancellationToken);

        // ------------------------------------
        // COMMIT TRANSACTION
        // ------------------------------------

        await transaction.CommitAsync(
            cancellationToken);

        return Ok(new
        {
            block.Id,

            block.TechnicianId,

            technicianName =
                technician.FullName,

            block.StartsAtUtc,

            block.EndsAtUtc,

            block.Reason,

            block.CreatedAtUtc,

            status = "Blocked",

            message =
                "Technician unavailable period created successfully."
        });
    }


    // ========================================
    // 6. CANCEL TECHNICIAN TIME BLOCK
    // ========================================

    [HttpPost("blocks/{blockId:guid}/cancel")]
    [Authorize(
        Roles = "Administrator,ServiceManager")]
    public async Task<IActionResult> CancelBlock(
        Guid blockId,
        CancellationToken cancellationToken)
    {
        // Perform conditional atomic update.
        //
        // A block can be cancelled only once.
        // Previous records remain available
        // for audit purposes.

        var cancelledAtUtc = DateTime.UtcNow;

        var affected =
            await _db.WorkshopTimeBlocks
                .Where(x =>
                    x.Id == blockId &&
                    x.CancelledAtUtc == null)
                .ExecuteUpdateAsync(
                    setters => setters
                        .SetProperty(
                            x => x.CancelledAtUtc,
                            cancelledAtUtc),

                    cancellationToken);

        if (affected == 0)
        {
            var exists =
                await _db.WorkshopTimeBlocks
                    .AsNoTracking()
                    .AnyAsync(
                        x => x.Id == blockId,
                        cancellationToken);

            if (!exists)
            {
                return NotFound(new
                {
                    message =
                        "Technician time block not found."
                });
            }

            return Conflict(new
            {
                message =
                    "This time block has already been cancelled."
            });
        }

        return Ok(new
        {
            blockId,

            status = "Cancelled",

            cancelledAtUtc,

            message =
                "Technician time block cancelled successfully."
        });
    }


    // ========================================
    // 7. TIME INTERVAL VALIDATION
    // ========================================

    private static bool ValidInterval(
        DateTime start,
        DateTime end)
    {
        return
            start.Kind == DateTimeKind.Utc &&

            end.Kind == DateTimeKind.Utc &&

            start > DateTime.UtcNow &&

            end > start &&

            end - start <= TimeSpan.FromDays(14);
    }
}
