
using AutoOps.Api.Data;
using AutoOps.Api.Models;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

using System.Text.RegularExpressions;

namespace AutoOps.Api.Controllers;

// ========================================
// IMAGE RESPONSE DTO
// ========================================

public sealed record InspectionImageResponse(
    Guid Id,
    Guid InspectionReportId,
    string ContentType,
    long FileSizeBytes,
    DateTime UploadedAtUtc,
    string ImageUrl
);

// ========================================
// INSPECTION IMAGE CONTROLLER
// ========================================

[ApiController]
[Route("api/inspections/{inspectionId:guid}/images")]
[Authorize(
    Roles = "Administrator,ServiceManager,ServiceAdvisor")]
public class InspectionImagesController : ControllerBase
{
    private const long MaxFileSize = 5 * 1024 * 1024;

    private readonly AutoOpsDbContext _database;
    private readonly UserManager<ApplicationUser> _users;
    private readonly string _storageDirectory;

    public InspectionImagesController(
        AutoOpsDbContext database,
        UserManager<ApplicationUser> users,
        IConfiguration configuration,
        IWebHostEnvironment environment)
    {
        _database = database;
        _users = users;

        // Private storage location.
        // Never save uploads inside wwwroot.

        var configuredPath =
            configuration["Storage:InspectionImagesPath"];

        if (!string.IsNullOrWhiteSpace(configuredPath))
        {
            _storageDirectory =
                Path.GetFullPath(configuredPath);
        }
        else if (environment.IsDevelopment())
        {
            _storageDirectory = Path.Combine(
                Environment.GetFolderPath(
                    Environment.SpecialFolder.LocalApplicationData),
                "AutoOpsIntelligence",
                "InspectionImages");
        }
        else
        {
            throw new InvalidOperationException(
                "Private inspection image storage must " +
                "be configured for production.");
        }
    }

    // ========================================
    // POST - UPLOAD INSPECTION IMAGE
    // ========================================

    [HttpPost]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(6 * 1024 * 1024)]
    [RequestFormLimits(
        MultipartBodyLengthLimit = 6 * 1024 * 1024)]
    public async Task<IActionResult> UploadImage(
        Guid inspectionId,
        [FromForm] IFormFile? file)
    {
        // 1. Validate the incoming file.

        if (file == null || file.Length == 0)
        {
            return BadRequest(new
            {
                message = "Please select an image."
            });
        }

        if (file.Length > MaxFileSize)
        {
            return BadRequest(new
            {
                message = "Images must be 5 MB or smaller."
            });
        }

        // 2. Verify that the inspection exists.

        var inspectionExists =
            await _database.InspectionReports.AnyAsync(
                r => r.Id == inspectionId);

        if (!inspectionExists)
        {
            return NotFound(new
            {
                message = "Inspection report not found."
            });
        }

        // 3. Identify the authenticated staff member.

        var currentUser =
            await _users.GetUserAsync(User);

        if (currentUser == null)
        {
            return Unauthorized();
        }

        // 4. Limit the number of images per inspection.
        // A database-enforced quota will be needed
        // before supporting concurrent production uploads.

        var imageCount =
            await _database.InspectionImages.CountAsync(
                i => i.InspectionReportId == inspectionId);

        if (imageCount >= 10)
        {
            return BadRequest(new
            {
                message =
                    "An inspection can contain up to 10 images."
            });
        }

        // 5. Read the actual file signature.
        // Browser-supplied filenames and content types
        // are not sufficient to validate an upload.

        if (file.Length < 8)
        {
            return BadRequest(new
            {
                message = "Invalid image file."
            });
        }

        await using var source = file.OpenReadStream();

        var header = new byte[8];

        await source.ReadExactlyAsync(
            header.AsMemory(),
            HttpContext.RequestAborted);

        bool isJpeg =
            header[0] == 0xFF &&
            header[1] == 0xD8 &&
            header[2] == 0xFF;

        bool isPng =
            header.SequenceEqual(
                new byte[]
                {
                    137, 80, 78, 71,
                    13, 10, 26, 10
                });

        string contentType;
        string extension;

        if (isJpeg &&
            string.Equals(
                file.ContentType,
                "image/jpeg",
                StringComparison.OrdinalIgnoreCase))
        {
            contentType = "image/jpeg";
            extension = ".jpg";
        }
        else if (isPng &&
                 string.Equals(
                     file.ContentType,
                     "image/png",
                     StringComparison.OrdinalIgnoreCase))
        {
            contentType = "image/png";
            extension = ".png";
        }
        else
        {
            return BadRequest(new
            {
                message =
                    "Only valid JPEG and PNG image uploads are allowed."
            });
        }

        // 6. Generate a safe filename.
        // Do not use file.FileName from the browser.

        var storageKey =
            $"{Guid.NewGuid():N}{extension}";

        Directory.CreateDirectory(_storageDirectory);

        var fullPath = Path.Combine(
            _storageDirectory,
            storageKey);

        try
        {
            // 7. Save image bytes to private storage.

            await using (var output = new FileStream(
                fullPath,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None,
                81920,
                useAsync: true))
            {
                await output.WriteAsync(
                    header,
                    HttpContext.RequestAborted);

                await source.CopyToAsync(
                    output,
                    HttpContext.RequestAborted);
            }

            // 8. Save image metadata in PostgreSQL.

            var image = new InspectionImage
            {
                Id = Guid.NewGuid(),

                InspectionReportId = inspectionId,

                UploadedByUserId = currentUser.Id,

                StorageKey = storageKey,

                ContentType = contentType,

                FileSizeBytes = file.Length,

                UploadedAtUtc = DateTime.UtcNow
            };

            _database.InspectionImages.Add(image);

            await _database.SaveChangesAsync();

            // 9. Return the uploaded image details.

            return CreatedAtAction(
                nameof(GetImage),
                new
                {
                    inspectionId,
                    imageId = image.Id
                },
                ToResponse(image));
        }
        catch
        {
            // If saving fails, attempt to remove
            // the file to avoid leaving an orphan.

            try
            {
                if (System.IO.File.Exists(fullPath))
                {
                    System.IO.File.Delete(fullPath);
                }
            }
            catch (IOException)
            {
                // Cleanup failures should be logged
                // and monitored in production.
            }

            throw;
        }
    }

    // ========================================
    // GET - LIST INSPECTION IMAGES
    // ========================================

    [HttpGet]
    public async Task<IActionResult> GetImages(
        Guid inspectionId)
    {
        var exists =
            await _database.InspectionReports.AnyAsync(
                r => r.Id == inspectionId);

        if (!exists)
        {
            return NotFound(new
            {
                message = "Inspection report not found."
            });
        }

        var images = await _database.InspectionImages
            .AsNoTracking()
            .Where(i =>
                i.InspectionReportId == inspectionId)
            .OrderByDescending(i => i.UploadedAtUtc)
            .ToListAsync();

        return Ok(images.Select(ToResponse));
    }

    // ========================================
    // GET - VIEW AN AUTHORIZED IMAGE
    // ========================================

    [HttpGet("{imageId:guid}")]
    public async Task<IActionResult> GetImage(
        Guid inspectionId,
        Guid imageId)
    {
        var image = await _database.InspectionImages
            .AsNoTracking()
            .FirstOrDefaultAsync(i =>
                i.Id == imageId &&
                i.InspectionReportId == inspectionId);

        if (image == null)
        {
            return NotFound();
        }

        // Defense against an unsafe storage key.
        if (!Regex.IsMatch(
            image.StorageKey,
            @"\A[0-9a-f]{32}\.(jpg|png)\z"))
        {
            return NotFound();
        }

        var fullPath = Path.Combine(
            _storageDirectory,
            image.StorageKey);

        if (!System.IO.File.Exists(fullPath))
        {
            return NotFound();
        }

        // Prevent browsers from guessing MIME types
        // or caching sensitive inspection photographs.

        Response.Headers["X-Content-Type-Options"] =
            "nosniff";

        Response.Headers.CacheControl = "no-store";

        return PhysicalFile(
            fullPath,
            image.ContentType);
    }

    // ========================================
    // MAP ENTITY TO RESPONSE DTO
    // ========================================

    private static InspectionImageResponse ToResponse(
        InspectionImage image)
    {
        return new InspectionImageResponse(
            image.Id,
            image.InspectionReportId,
            image.ContentType,
            image.FileSizeBytes,
            image.UploadedAtUtc,
            $"/api/inspections/" +
            $"{image.InspectionReportId}/images/{image.Id}"
        );
    }
}
