
using System.Data;
using System.Security.Claims;
using System.Text.RegularExpressions;

using AutoOps.Api.Data;
using AutoOps.Api.Models;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

using Npgsql;

namespace AutoOps.Api.Controllers;

// ============================================
// AUTOOPS — RENTAL API REQUESTS
// ============================================

public sealed record CreateRentalVehicleRequest(
    string RegistrationNumber,
    string Make,
    string Model,
    int Year,
    string Category,
    decimal DailyRate,
    string CurrencyCode,
    bool IsDemo
);

public sealed record CreateRentalReservationRequest(
    Guid RentalFleetVehicleId,
    string CustomerReference,
    DateTime StartsAtUtc,
    DateTime EndsAtUtc,
    Guid? LinkedRepairAppointmentId
);

public sealed record CancelRentalReservationRequest(
    string Reason
);

// ============================================
// RENTAL FLEET API
// ============================================

[ApiController]
[Route("api/rentals")]
[Authorize(
    Roles = "Administrator,ServiceManager,ServiceAdvisor")]
public sealed class RentalFleetController : ControllerBase
{
    private readonly AutoOpsDbContext _db;

    public RentalFleetController(AutoOpsDbContext db)
    {
        _db = db;
    }

    // ========================================
    // GET FLEET INVENTORY
    // ========================================

    [HttpGet("vehicles")]
    public async Task<IActionResult> GetVehicles(
        CancellationToken ct)
    {
        var vehicles = await _db.RentalFleetVehicles
            .AsNoTracking()
            .OrderBy(x => x.RegistrationNumber)
            .Select(x => new
            {
                x.Id,
                x.RegistrationNumber,
                x.Make,
                x.Model,
                x.Year,
                x.Category,
                x.DailyRate,
                x.CurrencyCode,
                status = x.Status.ToString(),
                x.IsDemo,
                x.CreatedAtUtc
            })
            .ToListAsync(ct);

        return Ok(vehicles);
    }

    // ========================================
    // REGISTER RENTAL VEHICLE
    // ========================================

    [HttpPost("vehicles")]
    [Authorize(Roles = "Administrator,ServiceManager")]
    public async Task<IActionResult> CreateVehicle(
        [FromBody] CreateRentalVehicleRequest request,
        CancellationToken ct)
    {
        var registration =
            (request.RegistrationNumber ?? "")
                .Trim()
                .ToUpperInvariant();

        var make = (request.Make ?? "").Trim();
        var model = (request.Model ?? "").Trim();
        var category = (request.Category ?? "").Trim();

        var currency =
            (request.CurrencyCode ?? "")
                .Trim()
                .ToUpperInvariant();

        if (!Regex.IsMatch(
            registration,
            @"\A[A-Z0-9-]{3,30}\z"))
        {
            return BadRequest(new
            {
                message =
                    "Registration must contain 3–30 letters, digits or hyphens."
            });
        }

        if (make.Length is < 2 or > 100 ||
            model.Length is < 1 or > 100 ||
            category.Length is < 2 or > 60)
        {
            return BadRequest(new
            {
                message =
                    "Check the vehicle make, model and category lengths."
            });
        }

        if (request.Year < 1980 ||
            request.Year > DateTime.UtcNow.Year + 1)
        {
            return BadRequest(new
            {
                message = "Invalid vehicle manufacturing year."
            });
        }

        if (request.DailyRate <= 0 ||
            request.DailyRate > 10000000m ||
            decimal.Round(request.DailyRate, 2) !=
                request.DailyRate)
        {
            return BadRequest(new
            {
                message =
                    "Daily rate must be positive and have at most two decimal places."
            });
        }

        if (!Regex.IsMatch(
            currency,
            @"\A[A-Z]{3}\z"))
        {
            return BadRequest(new
            {
                message =
                    "Currency must be a three-letter code."
            });
        }

        var vehicle = new RentalFleetVehicle
        {
            RegistrationNumber = registration,
            Make = make,
            Model = model,
            Year = request.Year,
            Category = category,
            DailyRate = request.DailyRate,
            CurrencyCode = currency,
            IsDemo = request.IsDemo,
            Status = RentalFleetStatus.Active
        };

        _db.RentalFleetVehicles.Add(vehicle);

        try
        {
            await _db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex)
            when (ex.InnerException is PostgresException
            {
                SqlState: PostgresErrorCodes.UniqueViolation
            })
        {
            return Conflict(new
            {
                message =
                    "A rental vehicle with this registration already exists."
            });
        }

        return Ok(new
        {
            vehicle.Id,
            vehicle.RegistrationNumber,
            vehicle.Make,
            vehicle.Model,
            vehicle.Year,
            vehicle.Category,
            vehicle.DailyRate,
            vehicle.CurrencyCode,
            status = vehicle.Status.ToString(),
            vehicle.IsDemo
        });
    }

    // ========================================
    // SEARCH VEHICLE AVAILABILITY
    // ========================================

    [HttpGet("availability")]
    public async Task<IActionResult> GetAvailability(
        [FromQuery] DateTime startsAtUtc,
        [FromQuery] DateTime endsAtUtc,
        CancellationToken ct)
    {
        if (!ValidRentalWindow(startsAtUtc, endsAtUtc))
        {
            return BadRequest(new
            {
                message =
                    "Supply a future UTC interval, up to 30 days long."
            });
        }

        // Reservations occupy a vehicle for
        // [start, end), so adjacent bookings
        // do not overlap.

        var reservedIds = await _db.RentalReservations
            .AsNoTracking()
            .Where(x =>
                x.CancelledAtUtc == null &&
                x.Status == RentalReservationStatus.Reserved &&
                x.StartsAtUtc < endsAtUtc &&
                x.EndsAtUtc > startsAtUtc)
            .Select(x => x.RentalFleetVehicleId)
            .Distinct()
            .ToListAsync(ct);

        var vehicles = await _db.RentalFleetVehicles
            .AsNoTracking()
            .Where(x =>
                x.Status == RentalFleetStatus.Active &&
                !reservedIds.Contains(x.Id))
            .OrderBy(x => x.Category)
            .ThenBy(x => x.DailyRate)
            .Select(x => new
            {
                x.Id,
                x.RegistrationNumber,
                x.Make,
                x.Model,
                x.Year,
                x.Category,
                x.DailyRate,
                x.CurrencyCode,
                x.IsDemo
            })
            .ToListAsync(ct);

        return Ok(new
        {
            startsAtUtc,
            endsAtUtc,
            availableCount = vehicles.Count,
            vehicles,
            note =
                "Availability is provisional and is rechecked when a reservation is submitted."
        });
    }

    // ========================================
    // GET RESERVATION HISTORY
    // ========================================

    [HttpGet("reservations")]
    public async Task<IActionResult> GetReservations(
        CancellationToken ct)
    {
        var reservations = await _db.RentalReservations
            .AsNoTracking()
            .OrderByDescending(x => x.CreatedAtUtc)
            .Take(100)
            .Select(x => new
            {
                x.Id,
                x.RentalFleetVehicleId,
                registrationNumber =
                    x.RentalFleetVehicle.RegistrationNumber,
                vehicleName =
                    x.RentalFleetVehicle.Make + " " +
                    x.RentalFleetVehicle.Model,
                x.CustomerReference,
                x.LinkedRepairAppointmentId,
                x.StartsAtUtc,
                x.EndsAtUtc,
                status = x.Status.ToString(),
                x.DailyRateSnapshot,
                x.ChargeableDays,
                x.QuotedBaseAmount,
                x.CurrencyCodeSnapshot,
                x.CreatedByUserId,
                x.CreatedAtUtc,
                x.CancelledAtUtc
            })
            .ToListAsync(ct);

        return Ok(reservations);
    }

    // ========================================
    // CREATE RENTAL RESERVATION
    // ========================================

    [HttpPost("reservations")]
    [Authorize(Roles = "Administrator,ServiceManager")]
    public async Task<IActionResult> CreateReservation(
        [FromBody] CreateRentalReservationRequest request,
        CancellationToken ct)
    {
        if (request.RentalFleetVehicleId == Guid.Empty ||
            !ValidRentalWindow(
                request.StartsAtUtc,
                request.EndsAtUtc))
        {
            return BadRequest(new
            {
                message =
                    "Provide a valid rental vehicle and future UTC rental period."
            });
        }

        if (request.LinkedRepairAppointmentId == Guid.Empty)
        {
            return BadRequest(new
            {
                message = "Invalid linked repair appointment ID."
            });
        }

        // This is an opaque booking reference,
        // not verified customer identity.
        // Do not put names or phone numbers here.

        var customerReference =
            (request.CustomerReference ?? "").Trim();

        if (!Regex.IsMatch(
            customerReference,
            @"\A[A-Za-z0-9][A-Za-z0-9._-]{2,63}\z"))
        {
            return BadRequest(new
            {
                message =
                    "Customer reference must be 3–64 characters using letters, digits, dot, underscore or hyphen."
            });
        }

        if (!Guid.TryParse(
            User.FindFirstValue(ClaimTypes.NameIdentifier),
            out var staffUserId))
        {
            return Unauthorized();
        }

        await using var transaction =
            await _db.Database.BeginTransactionAsync(
                IsolationLevel.ReadCommitted,
                ct);

        // Lock the fleet row before checking
        // overlapping reservations.
        //
        // All reservation creation through
        // this endpoint uses the same lock.

        var rentalVehicle = await _db.RentalFleetVehicles
            .FromSqlInterpolated(
                $"""
                SELECT * FROM rental_fleet_vehicles
                WHERE "Id" = {request.RentalFleetVehicleId}
                FOR UPDATE
                """)
            .SingleOrDefaultAsync(ct);

        if (rentalVehicle == null)
        {
            return NotFound(new
            {
                message = "Rental vehicle not found."
            });
        }

        if (rentalVehicle.Status != RentalFleetStatus.Active)
        {
            return Conflict(new
            {
                message =
                    "This vehicle is not active in the rental fleet."
            });
        }

        // Check the latest reservation data
        // while holding the vehicle lock.

        var overlapping = await _db.RentalReservations
            .AnyAsync(x =>
                x.RentalFleetVehicleId ==
                    request.RentalFleetVehicleId &&
                x.Status == RentalReservationStatus.Reserved &&
                x.CancelledAtUtc == null &&
                x.StartsAtUtc < request.EndsAtUtc &&
                x.EndsAtUtc > request.StartsAtUtc,
                ct);

        if (overlapping)
        {
            return Conflict(new
            {
                message =
                    "This rental vehicle is already reserved during the selected period."
            });
        }

        // Optional link to a confirmed repair.
        // Rental-only reservations skip this.

        if (request.LinkedRepairAppointmentId.HasValue)
        {
            var repair = await _db.RepairAppointments
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    x => x.Id ==
                        request.LinkedRepairAppointmentId.Value,
                    ct);

            if (repair == null ||
                repair.Status != RepairAppointmentStatus.Confirmed ||
                repair.CancelledAtUtc != null)
            {
                return Conflict(new
                {
                    message =
                        "A replacement rental requires an active confirmed repair appointment."
                });
            }

            if (request.StartsAtUtc > repair.StartsAtUtc ||
                request.EndsAtUtc < repair.EndsAtUtc)
            {
                return Conflict(new
                {
                    message =
                        "The rental period must cover the confirmed repair appointment."
                });
            }

            var linkedRentalExists =
                await _db.RentalReservations.AnyAsync(x =>
                    x.LinkedRepairAppointmentId ==
                        request.LinkedRepairAppointmentId &&
                    x.Status == RentalReservationStatus.Reserved &&
                    x.CancelledAtUtc == null,
                    ct);

            if (linkedRentalExists)
            {
                return Conflict(new
                {
                    message =
                        "This repair appointment already has a linked active rental."
                });
            }
        }

        // Quote is calculated by the server.
        // Each commenced 24-hour period is
        // counted as a full rental day.
        //
        // This is not a final invoice and
        // excludes tax, deposits and extras.

        var chargeableDays = (int)Math.Ceiling(
            (request.EndsAtUtc -
             request.StartsAtUtc).TotalDays);

        var quotedBaseAmount =
            chargeableDays * rentalVehicle.DailyRate;

        var reservation = new RentalReservation
        {
            RentalFleetVehicleId =
                request.RentalFleetVehicleId,

            LinkedRepairAppointmentId =
                request.LinkedRepairAppointmentId,

            CustomerReference = customerReference,

            StartsAtUtc = request.StartsAtUtc,
            EndsAtUtc = request.EndsAtUtc,

            Status = RentalReservationStatus.Reserved,

            DailyRateSnapshot = rentalVehicle.DailyRate,
            ChargeableDays = chargeableDays,
            QuotedBaseAmount = quotedBaseAmount,
            CurrencyCodeSnapshot = rentalVehicle.CurrencyCode,

            CreatedByUserId = staffUserId
        };

        _db.RentalReservations.Add(reservation);

        try
        {
            await _db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }
        catch (DbUpdateException ex)
            when (ex.InnerException is PostgresException
            {
                SqlState: PostgresErrorCodes.UniqueViolation
            })
        {
            return Conflict(new
            {
                message =
                    "A conflicting linked rental reservation already exists."
            });
        }

        return Ok(new
        {
            reservation.Id,
            reservation.RentalFleetVehicleId,
            reservation.LinkedRepairAppointmentId,
            reservation.CustomerReference,
            reservation.StartsAtUtc,
            reservation.EndsAtUtc,
            status = reservation.Status.ToString(),
            reservation.ChargeableDays,
            reservation.DailyRateSnapshot,
            reservation.QuotedBaseAmount,
            reservation.CurrencyCodeSnapshot,
            reservation.CreatedAtUtc,
            message =
                "Rental reservation saved. Customer identification, payment and vehicle handover must be handled separately."
        });
    }

    // ========================================
    // CANCEL RESERVATION
    // ========================================

    [HttpPost("reservations/{id:guid}/cancel")]
    [Authorize(Roles = "Administrator,ServiceManager")]
    public async Task<IActionResult> CancelReservation(
        Guid id,
        [FromBody] CancelRentalReservationRequest request,
        CancellationToken ct)
    {
        var reason = (request.Reason ?? "").Trim();

        if (reason.Length is < 10 or > 500)
        {
            return BadRequest(new
            {
                message =
                    "Cancellation reason must contain 10–500 characters."
            });
        }

        if (!Guid.TryParse(
            User.FindFirstValue(ClaimTypes.NameIdentifier),
            out var staffUserId))
        {
            return Unauthorized();
        }

        var now = DateTime.UtcNow;

        var affected = await _db.RentalReservations
            .Where(x =>
                x.Id == id &&
                x.Status == RentalReservationStatus.Reserved &&
                x.CancelledAtUtc == null &&
                x.StartsAtUtc > now)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(
                        x => x.Status,
                        RentalReservationStatus.Cancelled)
                    .SetProperty(
                        x => x.CancelledAtUtc,
                        now)
                    .SetProperty(
                        x => x.CancelledByUserId,
                        (Guid?)staffUserId)
                    .SetProperty(
                        x => x.CancellationReason,
                        reason),
                ct);

        if (affected == 0)
        {
            return Conflict(new
            {
                message =
                    "Reservation not found, already cancelled, or the rental period has begun."
            });
        }

        return Ok(new
        {
            reservationId = id,
            status = "Cancelled",
            cancelledAtUtc = now
        });
    }

    // ========================================
    // VALIDATE UTC RENTAL WINDOW
    // ========================================

    private static bool ValidRentalWindow(
        DateTime start,
        DateTime end)
    {
        var now = DateTime.UtcNow;

        return
            start.Kind == DateTimeKind.Utc &&
            end.Kind == DateTimeKind.Utc &&
            start > now.AddMinutes(5) &&
            start <= now.AddDays(180) &&
            end > start &&
            end - start <= TimeSpan.FromDays(30);
    }
}
