
namespace AutoOps.Api.Models;

// ========================================
// INSPECTION IMAGE ENTITY
// ========================================

public class InspectionImage
{
    // Unique image record ID
    public Guid Id { get; set; } = Guid.NewGuid();

    // The inspection this image belongs to
    public Guid InspectionReportId { get; set; }

    public InspectionReport InspectionReport { get; set; }
        = null!;

    // Staff member who uploaded the image
    public Guid UploadedByUserId { get; set; }

    public ApplicationUser UploadedByUser { get; set; }
        = null!;

    // Server-generated storage filename
    // Never supplied by the browser
    public string StorageKey { get; set; } = string.Empty;

    // Validated image media type
    // e.g. image/jpeg or image/png
    public string ContentType { get; set; } = string.Empty;

    // Size of the uploaded image in bytes
    public long FileSizeBytes { get; set; }

    // UTC upload timestamp
    public DateTime UploadedAtUtc { get; set; }
        = DateTime.UtcNow;
}
