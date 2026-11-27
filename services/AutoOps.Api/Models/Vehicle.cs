
namespace AutoOps.Api.Models;

public class Vehicle
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string RegistrationNumber { get; set; } = string.Empty;

    public string Make { get; set; } = string.Empty;

    public string Model { get; set; } = string.Empty;

    public int Year { get; set; }

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}
