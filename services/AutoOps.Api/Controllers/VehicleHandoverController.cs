
using System.Data;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

using AutoOps.Api.Data;
using AutoOps.Api.Models;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

using Npgsql;

namespace AutoOps.Api.Controllers;

// ============================================
// AUTOOPS INTELLIGENCE
// VERIFIED VEHICLE HANDOVER CONTROLLER
// ============================================
//
// Provides:
// - Pickup and return inspection records
// - Staff-controlled inspection sessions
// - Guided vehicle photo checklist
// - Short-lived photo capture challenges
// - Exact duplicate photograph detection
// - Private photograph retrieval
// - Staff inspection sign-off
//
// Photos remain advisory evidence.
// Camera authenticity and vehicle identity
// cannot be guaranteed by a browser alone.
//
// ============================================

public sealed record HandoverCaptureRequest(
    string View
);

public sealed record CompleteHandoverRequest(
    int OdometerReading,
    int FuelLevelPercent,
    string ConditionNotes,
    bool RegistrationConfirmed,
    bool CoverageConfirmed,
    bool PhysicalChecksConfirmed
);

[ApiController]
[Route("api/rentals")]
[Authorize(
    Roles = "Administrator,ServiceManager,ServiceAdvisor")]
public sealed class VehicleHandoverController : ControllerBase
{
    private readonly AutoOpsDbContext _db;

    private const long MaxImageBytes = 2 * 1024 * 1024;

    private static readonly HandoverView[] RequiredViews =
        Enum.GetValues<HandoverView>();

    private static string PhotoDirectory =>
        Path.Combine(
            Environment.GetFolderPath(
                Environment.SpecialFolder.LocalApplicationData),
            "AutoOpsIntelligence",
            "VerifiedHandoverPhotos");

    public VehicleHandoverController(
        AutoOpsDbContext db)
    {
        _db = db;
    }

    // ========================================
    // 1. GET HANDOVER DETAILS
    // ========================================

    [HttpGet(
        "reservations/{reservationId:guid}/handover")]
    public async Task<IActionResult> GetHandover(
        Guid reservationId,
        CancellationToken ct)
    {
        var reservation =
            await _db.RentalReservations
                .AsNoTracking()
                .Include(x => x.RentalFleetVehicle)
                .FirstOrDefaultAsync(
                    x => x.Id == reservationId,
                    ct);

        if (reservation == null)
        {
            return NotFound(new
            {
                message = "We couldn't find this booking."
            });
        }

        var sessions =
            await _db.VehicleHandoverSessions
                .AsNoTracking()
                .Include(x => x.Photos)
                .Where(x =>
                    x.RentalReservationId == reservationId)
                .OrderBy(x => x.StartedAtUtc)
                .ToListAsync(ct);

        return Ok(new
        {
            reservationId,

            customerReference =
                reservation.CustomerReference,

            vehicleName =
                reservation.RentalFleetVehicle.Make +
                " " +
                reservation.RentalFleetVehicle.Model,

            registrationNumber =
                reservation.RentalFleetVehicle
                    .RegistrationNumber,

            isDemo =
                reservation.RentalFleetVehicle.IsDemo,

            bookingStatus =
                reservation.Status.ToString(),

            requiredViews =
                RequiredViews.Select(
                    x => x.ToString()).ToArray(),

            sessions = sessions.Select(session => new
            {
                session.Id,

                stage = session.Stage.ToString(),

                progress = session.Progress.ToString(),

                session.StartedAtUtc,

                session.CompletedAtUtc,

                session.CompletedByUserId,

                session.ConditionNotes,

                session.OdometerReading,

                session.FuelLevelPercent,

                session.RegistrationConfirmed,

                session.CoverageConfirmed,

                session.PhysicalChecksConfirmed,

                completedViewCount =
                    session.Photos.Count,

                photos = session.Photos
                    .OrderBy(x => x.View)
                    .Select(photo => new
                    {
                        photo.Id,

                        view = photo.View.ToString(),

                        photo.CapturedAtUtc,

                        photo.FileSizeBytes,

                        photoUrl =
                            "/api/rentals/handover/photos/" +
                            photo.Id +
                            "/file"
                    })
                    .ToArray()
            }).ToArray()
        });
    }

    // ========================================
    // 2. START PICKUP OR RETURN INSPECTION
    // ========================================

    [HttpPost(
        "reservations/{reservationId:guid}/handover/{stage}/start")]
    public async Task<IActionResult> StartHandover(
        Guid reservationId,
        string stage,
        CancellationToken ct)
    {
        if (!Enum.TryParse<HandoverStage>(
                stage,
                true,
                out var parsedStage) ||
            !Enum.IsDefined(parsedStage))
        {
            return BadRequest(new
            {
                message =
                    "Please choose vehicle pickup or return."
            });
        }

        if (!TryGetStaffId(out var staffId))
        {
            return Unauthorized();
        }

        var reservation =
            await _db.RentalReservations
                .AsNoTracking()
                .Include(x => x.RentalFleetVehicle)
                .FirstOrDefaultAsync(
                    x => x.Id == reservationId,
                    ct);

        if (reservation == null)
        {
            return NotFound(new
            {
                message = "We couldn't find this booking."
            });
        }

        if (reservation.Status !=
                RentalReservationStatus.Reserved ||
            reservation.CancelledAtUtc != null)
        {
            return Conflict(new
            {
                message =
                    "This booking is no longer active."
            });
        }

        var existing =
            await _db.VehicleHandoverSessions
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    x =>
                        x.RentalReservationId ==
                            reservationId &&
                        x.Stage == parsedStage,
                    ct);

        if (existing != null)
        {
            if (existing.Progress ==
                HandoverProgress.InProgress)
            {
                return Ok(new
                {
                    sessionId = existing.Id,

                    stage = parsedStage.ToString(),

                    message =
                        "Your inspection is ready to continue."
                });
            }

            return Conflict(new
            {
                message =
                    "This handover has already been recorded."
            });
        }

        if (parsedStage == HandoverStage.Return)
        {
            var pickupComplete =
                await _db.VehicleHandoverSessions
                    .AsNoTracking()
                    .AnyAsync(
                        x =>
                            x.RentalReservationId ==
                                reservationId &&
                            x.Stage ==
                                HandoverStage.Pickup &&
                            x.Progress ==
                                HandoverProgress.StaffRecorded,
                        ct);

            if (!pickupComplete)
            {
                return Conflict(new
                {
                    message =
                        "Complete the pickup inspection before recording the vehicle return."
                });
            }

            if (!reservation.RentalFleetVehicle.IsDemo &&
                DateTime.UtcNow < reservation.StartsAtUtc)
            {
                return Conflict(new
                {
                    message =
                        "You cannot record a vehicle return before the rental starts."
                });
            }
        }

        var session = new VehicleHandoverSession
        {
            Id = Guid.NewGuid(),

            RentalReservationId = reservationId,

            Stage = parsedStage,

            Progress = HandoverProgress.InProgress,

            StartedByUserId = staffId,

            StartedAtUtc = DateTime.UtcNow
        };

        _db.VehicleHandoverSessions.Add(session);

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
                    "An inspection already exists for this handover. Refresh the page to continue."
            });
        }

        return Ok(new
        {
            sessionId = session.Id,

            stage = parsedStage.ToString(),

            message =
                "Inspection started. Follow each photo instruction."
        });
    }

    // ========================================
    // 3. REQUEST A PHOTO CAPTURE
    // ========================================

    [HttpPost(
        "handover/sessions/{sessionId:guid}/challenge")]
    public async Task<IActionResult> RequestCapture(
        Guid sessionId,
        [FromBody] HandoverCaptureRequest request,
        CancellationToken ct)
    {
        if (!Enum.TryParse<HandoverView>(
                request.View,
                true,
                out var view) ||
            !Enum.IsDefined(view))
        {
            return BadRequest(new
            {
                message =
                    "Please choose a valid vehicle view."
            });
        }

        await using var transaction =
            await _db.Database.BeginTransactionAsync(
                IsolationLevel.ReadCommitted,
                ct);

        var session = await LockSession(
            sessionId,
            ct);

        if (session == null)
        {
            return NotFound(new
            {
                message =
                    "We couldn't find this inspection."
            });
        }

        if (session.Progress !=
            HandoverProgress.InProgress)
        {
            return Conflict(new
            {
                message =
                    "This inspection has already been recorded."
            });
        }

        var existingPhoto =
            await _db.VehicleHandoverPhotos
                .AsNoTracking()
                .AnyAsync(
                    x =>
                        x.VehicleHandoverSessionId ==
                            sessionId &&
                        x.View == view,
                    ct);

        if (existingPhoto)
        {
            return Conflict(new
            {
                message =
                    "This part of the vehicle has already been photographed."
            });
        }

        var token = Convert.ToHexString(
            RandomNumberGenerator.GetBytes(24));

        session.CaptureTokenHash =
            HashText(token);

        session.CaptureView = view;

        session.CaptureExpiresAtUtc =
            DateTime.UtcNow.AddMinutes(2);

        await _db.SaveChangesAsync(ct);

        await transaction.CommitAsync(ct);

        return Ok(new
        {
            captureToken = token,

            view = view.ToString(),

            expiresAtUtc =
                session.CaptureExpiresAtUtc
        });
    }

    // ========================================
    // 4. SAVE CAPTURED PHOTO
    // ========================================

    [HttpPost(
        "handover/sessions/{sessionId:guid}/photos")]
    [RequestSizeLimit(3 * 1024 * 1024)]
    [RequestFormLimits(
        MultipartBodyLengthLimit = 3 * 1024 * 1024)]
    public async Task<IActionResult> SavePhoto(
        Guid sessionId,
        [FromForm] string view,
        [FromForm] string captureToken,
        [FromForm] IFormFile photo,
        CancellationToken ct)
    {
        if (!Enum.TryParse<HandoverView>(
                view,
                true,
                out var selectedView) ||
            !Enum.IsDefined(selectedView))
        {
            return BadRequest(new
            {
                message =
                    "Please select the requested vehicle view."
            });
        }

        if (photo == null ||
            photo.Length < 10000 ||
            photo.Length > MaxImageBytes ||
            photo.ContentType != "image/jpeg")
        {
            return BadRequest(new
            {
                message =
                    "Please take a clear vehicle photo and try again. The picture must be under 2 MB."
            });
        }

        if (!TryGetStaffId(out var staffId))
        {
            return Unauthorized();
        }

        await using var buffer =
            new MemoryStream();

        await photo.CopyToAsync(buffer, ct);

        var bytes = buffer.ToArray();

        if (!ValidJpegSignature(bytes))
        {
            return BadRequest(new
            {
                message =
                    "We couldn't read this picture. Please take it again."
            });
        }

        var sha256 = Convert.ToHexString(
            SHA256.HashData(bytes))
            .ToLowerInvariant();

        await using var transaction =
            await _db.Database.BeginTransactionAsync(
                IsolationLevel.ReadCommitted,
                ct);

        var session = await LockSession(
            sessionId,
            ct);

        if (session == null)
        {
            return NotFound(new
            {
                message =
                    "We couldn't find this inspection."
            });
        }

        if (session.Progress !=
            HandoverProgress.InProgress)
        {
            return Conflict(new
            {
                message =
                    "This inspection has already been recorded."
            });
        }

        var tokenValid =
            !string.IsNullOrWhiteSpace(captureToken) &&
            captureToken.Length == 48 &&
            session.CaptureTokenHash?.Length == 64 &&
            session.CaptureView == selectedView &&
            session.CaptureExpiresAtUtc.HasValue &&
            session.CaptureExpiresAtUtc.Value >
                DateTime.UtcNow &&
            CryptographicOperations.FixedTimeEquals(
                Convert.FromHexString(
                    session.CaptureTokenHash),
                SHA256.HashData(
                    Encoding.UTF8.GetBytes(captureToken)));

        if (!tokenValid)
        {
            return Conflict(new
            {
                message =
                    "Your camera session has expired. Please take the photo again."
            });
        }

        var viewAlreadySaved =
            await _db.VehicleHandoverPhotos
                .AsNoTracking()
                .AnyAsync(
                    x =>
                        x.VehicleHandoverSessionId ==
                            sessionId &&
                        x.View == selectedView,
                    ct);

        if (viewAlreadySaved)
        {
            return Conflict(new
            {
                message =
                    "This vehicle view has already been saved."
            });
        }

        var duplicated =
            await _db.VehicleHandoverPhotos
                .AsNoTracking()
                .AnyAsync(
                    x => x.Sha256 == sha256,
                    ct);

        if (duplicated)
        {
            return Conflict(new
            {
                message =
                    "This exact picture has already been used. Please take a new photo of the vehicle."
            });
        }

        Directory.CreateDirectory(
            PhotoDirectory);

        var storageKey =
            Guid.NewGuid().ToString("N") +
            ".jpg";

        var filePath =
            Path.Combine(
                PhotoDirectory,
                storageKey);

        await System.IO.File.WriteAllBytesAsync(
            filePath,
            bytes,
            ct);

        var record = new VehicleHandoverPhoto
        {
            Id = Guid.NewGuid(),

            VehicleHandoverSessionId =
                sessionId,

            View = selectedView,

            StorageKey = storageKey,

            ContentType = "image/jpeg",

            FileSizeBytes = bytes.LongLength,

            Sha256 = sha256,

            CapturedByUserId = staffId,

            CapturedAtUtc = DateTime.UtcNow
        };

        _db.VehicleHandoverPhotos.Add(record);

        session.CaptureTokenHash = null;
        session.CaptureView = null;
        session.CaptureExpiresAtUtc = null;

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
            DeleteFileIfPresent(filePath);

            return Conflict(new
            {
                message =
                    "This photo or vehicle view has already been recorded."
            });
        }
        catch
        {
            DeleteFileIfPresent(filePath);
            throw;
        }

        return Ok(new
        {
            record.Id,

            view = selectedView.ToString(),

            record.CapturedAtUtc,

            message =
                "Photo saved. Continue to the next vehicle view."
        });
    }

    // ========================================
    // 5. VIEW PRIVATE PHOTO
    // ========================================

    [HttpGet(
        "handover/photos/{photoId:guid}/file")]
    public async Task<IActionResult> GetPhoto(
        Guid photoId,
        CancellationToken ct)
    {
        var photo =
            await _db.VehicleHandoverPhotos
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    x => x.Id == photoId,
                    ct);

        if (photo == null ||
            !Regex.IsMatch(
                photo.StorageKey,
                @"\A[0-9a-f]{32}\.jpg\z"))
        {
            return NotFound();
        }

        var path =
            Path.Combine(
                PhotoDirectory,
                photo.StorageKey);

        if (!System.IO.File.Exists(path))
        {
            return NotFound();
        }

        Response.Headers.CacheControl =
            "private, no-store";

        Response.Headers["X-Content-Type-Options"] =
            "nosniff";

        return PhysicalFile(
            path,
            "image/jpeg",
            enableRangeProcessing: false);
    }

    // ========================================
    // 6. COMPLETE STAFF INSPECTION
    // ========================================

    [HttpPost(
        "handover/sessions/{sessionId:guid}/complete")]
    public async Task<IActionResult> Complete(
        Guid sessionId,
        [FromBody] CompleteHandoverRequest request,
        CancellationToken ct)
    {
        if (!TryGetStaffId(out var staffId))
        {
            return Unauthorized();
        }

        if (request.OdometerReading < 0 ||
            request.OdometerReading > 2000000 ||
            request.FuelLevelPercent < 0 ||
            request.FuelLevelPercent > 100)
        {
            return BadRequest(new
            {
                message =
                    "Please check the mileage and fuel readings."
            });
        }

        var notes =
            request.ConditionNotes?.Trim() ?? "";

        if (notes.Length < 10 ||
            notes.Length > 2000)
        {
            return BadRequest(new
            {
                message =
                    "Please describe the vehicle condition in at least 10 characters."
            });
        }

        if (!request.RegistrationConfirmed ||
            !request.CoverageConfirmed ||
            !request.PhysicalChecksConfirmed)
        {
            return Conflict(new
            {
                message =
                    "Complete all vehicle checks before recording this inspection."
            });
        }

        await using var transaction =
            await _db.Database.BeginTransactionAsync(
                IsolationLevel.ReadCommitted,
                ct);

        var session =
            await LockSession(sessionId, ct);

        if (session == null)
        {
            return NotFound(new
            {
                message =
                    "We couldn't find this inspection."
            });
        }

        if (session.Progress !=
            HandoverProgress.InProgress)
        {
            return Conflict(new
            {
                message =
                    "This handover has already been recorded."
            });
        }

        var savedViews =
            await _db.VehicleHandoverPhotos
                .AsNoTracking()
                .Where(x =>
                    x.VehicleHandoverSessionId ==
                        sessionId)
                .Select(x => x.View)
                .ToListAsync(ct);

        var missingViews =
            RequiredViews
                .Where(x =>
                    !savedViews.Contains(x))
                .Select(x => x.ToString())
                .ToArray();

        if (missingViews.Length > 0)
        {
            return Conflict(new
            {
                message =
                    "Please take all required vehicle photos before completing the inspection.",

                missingViews
            });
        }

        if (session.Stage == HandoverStage.Return)
        {
            var pickup =
                await _db.VehicleHandoverSessions
                    .AsNoTracking()
                    .FirstOrDefaultAsync(
                        x =>
                            x.RentalReservationId ==
                                session.RentalReservationId &&
                            x.Stage ==
                                HandoverStage.Pickup &&
                            x.Progress ==
                                HandoverProgress.StaffRecorded,
                        ct);

            if (pickup == null)
            {
                return Conflict(new
                {
                    message =
                        "Please complete the pickup inspection first."
                });
            }

            if (pickup.OdometerReading.HasValue &&
                request.OdometerReading <
                    pickup.OdometerReading.Value)
            {
                return Conflict(new
                {
                    message =
                        "The return mileage is lower than the pickup mileage. Please check both readings."
                });
            }
        }

        session.OdometerReading =
            request.OdometerReading;

        session.FuelLevelPercent =
            request.FuelLevelPercent;

        session.ConditionNotes = notes;

        session.RegistrationConfirmed = true;

        session.CoverageConfirmed = true;

        session.PhysicalChecksConfirmed = true;

        session.Progress =
            HandoverProgress.StaffRecorded;

        session.CompletedByUserId = staffId;

        session.CompletedAtUtc =
            DateTime.UtcNow;

        session.CaptureTokenHash = null;
        session.CaptureView = null;
        session.CaptureExpiresAtUtc = null;

        await _db.SaveChangesAsync(ct);

        await transaction.CommitAsync(ct);

        return Ok(new
        {
            session.Id,

            stage = session.Stage.ToString(),

            progress = session.Progress.ToString(),

            session.CompletedAtUtc,

            message =
                "The vehicle inspection has been recorded. A copy can now be shared with the customer for review."
        });
    }

    // ========================================
    // 7. LOCK INSPECTION RECORD
    // ========================================

    private async Task<VehicleHandoverSession?>
        LockSession(
            Guid sessionId,
            CancellationToken ct)
    {
        var sessions =
            await _db.VehicleHandoverSessions
                .FromSqlInterpolated(
                    $"""
                    SELECT *
                    FROM vehicle_handover_sessions
                    WHERE "Id" = {sessionId}
                    FOR UPDATE
                    """)
                .ToListAsync(ct);

        return sessions.FirstOrDefault();
    }

    // ========================================
    // 8. READ STAFF ID
    // ========================================

    private bool TryGetStaffId(
        out Guid staffId)
    {
        return Guid.TryParse(
            User.FindFirstValue(
                ClaimTypes.NameIdentifier),
            out staffId);
    }

    // ========================================
    // 9. HASH CAPTURE TOKEN
    // ========================================

    private static string HashText(
        string value)
    {
        return Convert.ToHexString(
            SHA256.HashData(
                Encoding.UTF8.GetBytes(value)))
            .ToLowerInvariant();
    }

    // ========================================
    // 10. BASIC JPEG SIGNATURE CHECK
    // ========================================

    private static bool ValidJpegSignature(
        byte[] bytes)
    {
        return bytes.Length >= 10000 &&
               bytes[0] == 0xFF &&
               bytes[1] == 0xD8 &&
               bytes[2] == 0xFF &&
               bytes[^2] == 0xFF &&
               bytes[^1] == 0xD9;
    }

    // ========================================
    // 11. CLEAN UP FAILED FILE UPLOADS
    // ========================================

    private static void DeleteFileIfPresent(
        string path)
    {
        if (System.IO.File.Exists(path))
        {
            System.IO.File.Delete(path);
        }
    }
}
