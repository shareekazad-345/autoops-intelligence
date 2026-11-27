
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
// REQUEST CONTRACTS
// ============================================

public sealed record CreateRepairAppointmentRequest(
    Guid RepairEstimateId,
    Guid TechnicianId,
    DateTime StartsAtUtc,
    DateTime EndsAtUtc,
    string? Notes
);

public sealed record CancelRepairAppointmentRequest(
    string? Reason
);

// ============================================
// REPAIR APPOINTMENTS CONTROLLER
// ============================================

[ApiController]
[Route("api/repair-appointments")]
[Authorize(
    Roles = "Administrator,ServiceManager,ServiceAdvisor")]
public sealed class RepairAppointmentsController
    : ControllerBase
{
    private readonly AutoOpsDbContext _db;

    public RepairAppointmentsController(
        AutoOpsDbContext db)
    {
        _db = db;
    }

    // ========================================
    // GET — APPOINTMENT HISTORY
    // ========================================

    [HttpGet]
    public async Task<IActionResult> GetAppointments(
        [FromQuery] Guid? repairEstimateId,
        CancellationToken cancellationToken)
    {
        var query = _db.RepairAppointments
            .AsNoTracking()
            .AsQueryable();

        if (repairEstimateId.HasValue)
        {
            query = query.Where(x =>
                x.RepairEstimateId == repairEstimateId.Value);
        }

        var appointments = await query
            .OrderByDescending(x => x.StartsAtUtc)
            .Take(100)
            .Select(x => new
            {
                x.Id,
                x.RepairEstimateId,
                x.TechnicianId,

                technicianName = x.Technician.FullName,

                x.StartsAtUtc,
                x.EndsAtUtc,

                status = x.Status.ToString(),

                x.Notes,
                x.CreatedAtUtc,
                x.CreatedByUserId,
                x.CancelledAtUtc,
                x.CancelledByUserId,
                x.CancellationReason
            })
            .ToListAsync(cancellationToken);

        return Ok(appointments);
    }

    // ========================================
    // POST — CONFIRM REPAIR APPOINTMENT
    // ========================================

    [HttpPost]
    [Authorize(
        Roles = "Administrator,ServiceManager")]
    public async Task<IActionResult> CreateAppointment(
        [FromBody] CreateRepairAppointmentRequest request,
        CancellationToken cancellationToken)
    {
        // ------------------------------------
        // 1. INPUT VALIDATION
        // ------------------------------------

        if (request.RepairEstimateId == Guid.Empty ||
            request.TechnicianId == Guid.Empty)
        {
            return BadRequest(new
            {
                message =
                    "A repair estimate and technician are required."
            });
        }

        if (!ValidInterval(
            request.StartsAtUtc,
            request.EndsAtUtc))
        {
            return BadRequest(new
            {
                message =
                    "Provide a future UTC interval longer than zero and no longer than seven days."
            });
        }

        var notes = request.Notes?.Trim() ?? "";

        if (notes.Length > 500)
        {
            return BadRequest(new
            {
                message =
                    "Appointment notes must not exceed 500 characters."
            });
        }

        if (!Guid.TryParse(
            User.FindFirstValue(ClaimTypes.NameIdentifier),
            out var userId))
        {
            return Unauthorized();
        }

        // ------------------------------------
        // 2. START DATABASE TRANSACTION
        // ------------------------------------

        await using var transaction =
            await _db.Database.BeginTransactionAsync(
                IsolationLevel.ReadCommitted,
                cancellationToken);

        // ------------------------------------
        // 3. LOCK TECHNICIAN'S CALENDAR
        // ------------------------------------

        // The existing time-block creation API
        // uses the same technician row lock.
        //
        // Therefore, two appointment/block
        // requests through these endpoints
        // cannot pass the conflict check
        // simultaneously for one technician.

        var technician = await _db.WorkshopTechnicians
            .FromSqlInterpolated(
                $"""
                SELECT * FROM workshop_technicians
                WHERE "Id" = {request.TechnicianId}
                FOR UPDATE
                """)
            .SingleOrDefaultAsync(cancellationToken);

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
                message = "Technician is inactive."
            });
        }

        // ------------------------------------
        // 4. VALIDATE FORMAL ESTIMATE
        // ------------------------------------

        var estimate = await _db.RepairEstimates
            .AsNoTracking()
            .Include(x => x.InspectionReport)
            .FirstOrDefaultAsync(
                x => x.Id == request.RepairEstimateId,
                cancellationToken);

        if (estimate == null)
        {
            return NotFound(new
            {
                message = "Repair estimate not found."
            });
        }

        // AI assessments alone do not
        // authorize workshop appointments.

        if (estimate.InspectionReport.Status.ToString()
            != "Approved")
        {
            return Conflict(new
            {
                message =
                    "The inspection has not been approved."
            });
        }

        // Require an authorized/final estimate.
        //
        // If your application's real estimate
        // state machine uses another final
        // authorization value, integrate it
        // explicitly before scheduling.

        var estimateStatus =
            estimate.Status.ToString();

        if (estimateStatus is not (
            "Approved" or "Accepted" or "Confirmed"))
        {
            return Conflict(new
            {
                message =
                    "The repair estimate is not yet authorized for scheduling."
            });
        }

        // ------------------------------------
        // 5. VERIFY HUMAN REVIEW
        // ------------------------------------

        var latestReview =
            await _db.InspectionHumanReviews
                .AsNoTracking()
                .Where(x =>
                    x.InspectionReportId ==
                    estimate.InspectionReportId)
                .OrderByDescending(x => x.CreatedAtUtc)
                .ThenByDescending(x => x.Id)
                .FirstOrDefaultAsync(cancellationToken);

        var decision =
            latestReview?.Decision.ToString();

        if (latestReview == null ||
            latestReview.Id != estimate.SourceHumanReviewId ||
            (decision != "Approve" &&
             decision != "Approved"))
        {
            return Conflict(new
            {
                message =
                    "The latest human approval does not authorize this repair estimate."
            });
        }

        // ------------------------------------
        // 6. PREVENT DUPLICATE ESTIMATE BOOKING
        // ------------------------------------

        var alreadyBooked =
            await _db.RepairAppointments
                .AnyAsync(
                    x =>
                        x.RepairEstimateId ==
                            request.RepairEstimateId &&
                        x.CancelledAtUtc == null,
                    cancellationToken);

        if (alreadyBooked)
        {
            return Conflict(new
            {
                message =
                    "This repair estimate already has an active appointment."
            });
        }

        // ------------------------------------
        // 7. CHECK UNAVAILABLE PERIODS
        // ------------------------------------

        var blocked =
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

        if (blocked)
        {
            return Conflict(new
            {
                message =
                    "Technician is unavailable during the requested period."
            });
        }

        // ------------------------------------
        // 8. CHECK EXISTING APPOINTMENTS
        // ------------------------------------

        var appointmentConflict =
            await _db.RepairAppointments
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

        if (appointmentConflict)
        {
            return Conflict(new
            {
                message =
                    "Technician already has a confirmed repair appointment in this period."
            });
        }

        // ------------------------------------
        // 9. SAVE CONFIRMED APPOINTMENT
        // ------------------------------------

        var appointment = new RepairAppointment
        {
            RepairEstimateId = request.RepairEstimateId,

            TechnicianId = request.TechnicianId,

            StartsAtUtc = request.StartsAtUtc,

            EndsAtUtc = request.EndsAtUtc,

            Status = RepairAppointmentStatus.Confirmed,

            Notes = notes,

            CreatedByUserId = userId,

            CreatedAtUtc = DateTime.UtcNow
        };

        _db.RepairAppointments.Add(appointment);

        try
        {
            await _db.SaveChangesAsync(
                cancellationToken);

            await transaction.CommitAsync(
                cancellationToken);
        }
        catch (DbUpdateException exception)
            when (
                exception.InnerException is
                    PostgresException
                    {
                        SqlState:
                            PostgresErrorCodes.UniqueViolation
                    }
            )
        {
            return Conflict(new
            {
                message =
                    "An active appointment already exists for this repair estimate."
            });
        }

        return Ok(new
        {
            appointment.Id,
            appointment.RepairEstimateId,
            appointment.TechnicianId,

            technicianName = technician.FullName,

            appointment.StartsAtUtc,
            appointment.EndsAtUtc,

            status = appointment.Status.ToString(),

            appointment.CreatedAtUtc,

            message =
                "Repair appointment confirmed."
        });
    }

    // ========================================
    // POST — CANCEL APPOINTMENT
    // ========================================

    [HttpPost("{appointmentId:guid}/cancel")]
    [Authorize(
        Roles = "Administrator,ServiceManager")]
    public async Task<IActionResult> CancelAppointment(
        Guid appointmentId,
        [FromBody] CancelRepairAppointmentRequest request,
        CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(
            User.FindFirstValue(ClaimTypes.NameIdentifier),
            out var userId))
        {
            return Unauthorized();
        }

        var reason = request.Reason?.Trim() ?? "";

        if (reason.Length is < 10 or > 500)
        {
            return BadRequest(new
            {
                message =
                    "Cancellation reason must contain 10–500 characters."
            });
        }

        // Execute an atomic conditional update
        // to prevent double cancellation.

        var affected = await _db.RepairAppointments
            .Where(x =>
                x.Id == appointmentId &&
                x.CancelledAtUtc == null &&
                x.Status ==
                    RepairAppointmentStatus.Confirmed)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(
                        x => x.Status,
                        RepairAppointmentStatus.Cancelled)
                    .SetProperty(
                        x => x.CancelledAtUtc,
                        DateTime.UtcNow)
                    .SetProperty(
                        x => x.CancelledByUserId,
                        (Guid?)userId)
                    .SetProperty(
                        x => x.CancellationReason,
                        reason),
                cancellationToken);

        if (affected == 0)
        {
            return NotFound(new
            {
                message =
                    "No active appointment found with this ID."
            });
        }

        return Ok(new
        {
            appointmentId,
            status = "Cancelled",
            message = "Repair appointment cancelled."
        });
    }

    // ========================================
    // UTC INTERVAL VALIDATION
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
            end - start <= TimeSpan.FromDays(7);
    }
}
