
using AutoOps.Api.Data;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AutoOps.Api.Controllers;

// ============================================
// AUTOOPS INTELLIGENCE
// WORKSHOP COORDINATION RECOMMENDATIONS
// ============================================
//
// Agent 4 scheduling foundation.
//
// Reads:
// - Active technicians
// - Technician specialties
// - Unavailable time blocks
// - Confirmed repair appointments
//
// Generates available appointment options.
//
// IMPORTANT:
// This endpoint is READ-ONLY.
// It cannot approve repairs or create bookings.
//
// ============================================

[ApiController]
[Route("api/workshop/recommendations")]
[Authorize(
    Roles = "Administrator,ServiceManager,ServiceAdvisor")]
public sealed class WorkshopRecommendationsController
    : ControllerBase
{
    private readonly AutoOpsDbContext _db;

    // Initial demonstration workshop hours.
    // Later these will be stored per branch.

    private const int OpeningHour = 9;
    private const int ClosingHour = 17;

    private const int SlotStepMinutes = 30;

    private const string WorkshopTimeZoneId =
        "Asia/Colombo";

    public WorkshopRecommendationsController(
        AutoOpsDbContext db)
    {
        _db = db;
    }

    // ========================================
    // GET AVAILABLE WORKSHOP SLOTS
    // ========================================

    // Example:
    //
    // GET /api/workshop/recommendations
    //     ?days=3
    //     &durationMinutes=120
    //     &specialty=Bodywork
    //     &maxResults=12

    [HttpGet]
    public async Task<IActionResult> GetRecommendations(
        [FromQuery] DateTimeOffset? fromUtc,
        [FromQuery] int days = 3,
        [FromQuery] int durationMinutes = 120,
        [FromQuery] string? specialty = null,
        [FromQuery] int maxResults = 12,
        CancellationToken cancellationToken = default)
    {
        // ====================================
        // 1. VALIDATE REQUEST
        // ====================================

        if (days is < 1 or > 14)
        {
            return BadRequest(new
            {
                message =
                    "Days must be between 1 and 14."
            });
        }

        if (durationMinutes is < 30 or > 480)
        {
            return BadRequest(new
            {
                message =
                    "Repair duration must be 30–480 minutes."
            });
        }

        if (maxResults is < 1 or > 25)
        {
            return BadRequest(new
            {
                message =
                    "Maximum results must be 1–25."
            });
        }

        var specialtyFilter =
            specialty?.Trim() ?? "";

        if (specialtyFilter.Length > 100)
        {
            return BadRequest(new
            {
                message =
                    "Specialty filter is too long."
            });
        }

        // Do not recommend slots in the past.

        var earliestStartUtc =
            fromUtc?.ToUniversalTime()
            ?? DateTimeOffset.UtcNow.AddMinutes(15);

        if (earliestStartUtc <
            DateTimeOffset.UtcNow)
        {
            return BadRequest(new
            {
                message =
                    "Recommendation start must not be in the past."
            });
        }

        if (earliestStartUtc >
            DateTimeOffset.UtcNow.AddDays(90))
        {
            return BadRequest(new
            {
                message =
                    "Recommendation start must be within 90 days."
            });
        }

        // ====================================
        // 2. WORKSHOP OPERATING TIME ZONE
        // ====================================

        var timeZone =
            TimeZoneInfo.FindSystemTimeZoneById(
                WorkshopTimeZoneId);

        var firstLocalDate =
            TimeZoneInfo.ConvertTime(
                earliestStartUtc,
                timeZone).Date;

        var lastLocalDate =
            firstLocalDate.AddDays(days - 1);

        DateTime ConvertLocalToUtc(
            DateTime localDate,
            int hour)
        {
            var localDateTime =
                DateTime.SpecifyKind(
                    localDate.Date.AddHours(hour),
                    DateTimeKind.Unspecified);

            return TimeZoneInfo.ConvertTimeToUtc(
                localDateTime,
                timeZone);
        }

        var searchStartUtc =
            ConvertLocalToUtc(
                firstLocalDate,
                OpeningHour);

        var searchEndUtc =
            ConvertLocalToUtc(
                lastLocalDate,
                ClosingHour);

        // ====================================
        // 3. LOAD QUALIFIED TECHNICIANS
        // ====================================

        var technicianQuery =
            _db.WorkshopTechnicians
                .AsNoTracking()
                .Where(x => x.IsActive);

        if (!string.IsNullOrWhiteSpace(
            specialtyFilter))
        {
            technicianQuery =
                technicianQuery.Where(x =>
                    EF.Functions.ILike(
                        x.Specialty,
                        "%" + specialtyFilter + "%"));
        }

        var technicians =
            await technicianQuery
                .OrderBy(x => x.FullName)
                .Take(100)
                .Select(x => new
                {
                    x.Id,
                    x.FullName,
                    x.Specialty
                })
                .ToListAsync(cancellationToken);

        if (technicians.Count == 0)
        {
            return Ok(new
            {
                status = "NoMatchingTechnicians",
                timeZone = WorkshopTimeZoneId,
                days,
                durationMinutes,
                specialty = specialtyFilter,
                recommendations = Array.Empty<object>(),
                message =
                    "No active technicians match the requested specialty."
            });
        }

        var technicianIds =
            technicians.Select(x => x.Id).ToArray();

        // ====================================
        // 4. LOAD UNAVAILABLE TIME BLOCKS
        // ====================================

        var timeBlocks =
            await _db.WorkshopTimeBlocks
                .AsNoTracking()
                .Where(x =>
                    technicianIds.Contains(
                        x.TechnicianId) &&

                    x.CancelledAtUtc == null &&

                    x.StartsAtUtc < searchEndUtc &&

                    x.EndsAtUtc > searchStartUtc)
                .Select(x => new
                {
                    x.TechnicianId,
                    x.StartsAtUtc,
                    x.EndsAtUtc
                })
                .ToListAsync(cancellationToken);

        // ====================================
        // 5. LOAD CONFIRMED APPOINTMENTS
        // ====================================

        var appointments =
            await _db.RepairAppointments
                .AsNoTracking()
                .Where(x =>
                    technicianIds.Contains(
                        x.TechnicianId) &&

                    x.CancelledAtUtc == null &&

                    x.Status ==
                        AutoOps.Api.Models
                            .RepairAppointmentStatus
                            .Confirmed &&

                    x.StartsAtUtc < searchEndUtc &&

                    x.EndsAtUtc > searchStartUtc)
                .Select(x => new
                {
                    x.TechnicianId,
                    x.StartsAtUtc,
                    x.EndsAtUtc
                })
                .ToListAsync(cancellationToken);

        // ====================================
        // 6. GENERATE AVAILABLE SLOTS
        // ====================================

        var recommendations =
            new List<object>();

        var repairDuration =
            TimeSpan.FromMinutes(durationMinutes);

        // Generate slots chronologically.
        //
        // No random AI-generated availability.
        // Every option comes from actual
        // workshop calendar records.

        for (var day = 0; day < days; day++)
        {
            var localDate =
                firstLocalDate.AddDays(day);

            var openingUtc =
                ConvertLocalToUtc(
                    localDate,
                    OpeningHour);

            var closingUtc =
                ConvertLocalToUtc(
                    localDate,
                    ClosingHour);

            for (
                var slotStart = openingUtc;
                slotStart + repairDuration <= closingUtc;
                slotStart =
                    slotStart.AddMinutes(
                        SlotStepMinutes))
            {
                if (slotStart <=
                    earliestStartUtc.UtcDateTime)
                {
                    continue;
                }

                var slotEnd =
                    slotStart + repairDuration;

                foreach (var technician in technicians)
                {
                    // --------------------------------
                    // CHECK UNAVAILABLE TIME
                    // --------------------------------

                    var blocked = timeBlocks.Any(x =>
                        x.TechnicianId ==
                            technician.Id &&

                        x.StartsAtUtc < slotEnd &&

                        x.EndsAtUtc > slotStart);

                    if (blocked)
                    {
                        continue;
                    }

                    // --------------------------------
                    // CHECK REPAIR BOOKINGS
                    // --------------------------------

                    var booked = appointments.Any(x =>
                        x.TechnicianId ==
                            technician.Id &&

                        x.StartsAtUtc < slotEnd &&

                        x.EndsAtUtc > slotStart);

                    if (booked)
                    {
                        continue;
                    }

                    // --------------------------------
                    // ADD AVAILABLE OPTION
                    // --------------------------------

                    recommendations.Add(new
                    {
                        technicianId =
                            technician.Id,

                        technicianName =
                            technician.FullName,

                        specialty =
                            technician.Specialty,

                        startsAtUtc =
                            slotStart,

                        endsAtUtc =
                            slotEnd,

                        durationMinutes,

                        status = "Tentative",

                        requiresHumanConfirmation = true,

                        requiresAuthorizedRepairEstimate = true
                    });

                    if (recommendations.Count >=
                        maxResults)
                    {
                        break;
                    }
                }

                if (recommendations.Count >=
                    maxResults)
                {
                    break;
                }
            }

            if (recommendations.Count >=
                maxResults)
            {
                break;
            }
        }

        // ====================================
        // 7. RETURN RECOMMENDATIONS
        // ====================================

        return Ok(new
        {
            status = recommendations.Count > 0
                ? "RecommendationsAvailable"
                : "NoAvailableSlots",

            timeZone = WorkshopTimeZoneId,

            operatingHoursLocal =
                "09:00–17:00",

            days,

            durationMinutes,

            specialty = specialtyFilter,

            technicianCount = technicians.Count,

            recommendationCount =
                recommendations.Count,

            recommendations,

            bookingPolicy = new
            {
                previewOnly = true,

                requiresHumanConfirmation = true,

                requiresAuthorizedRepairEstimate = true,

                availabilityMayChangeBeforeConfirmation =
                    true
            },

            message =
                "These are tentative schedule options. An authorized repair estimate and staff confirmation are required before booking."
        });
    }
}
