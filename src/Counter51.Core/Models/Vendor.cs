namespace Counter51.Core.Models;

/// <summary>
/// Represents a vendor/publisher that provides COUNTER reports
/// </summary>
public class Vendor
{
    public int Id { get; set; }
    public required string Name { get; set; }

    public string? BaseUrl { get; set; }

    public string? CustomerId { get; set; }

    public string? RequestorId { get; set; }

    public string? ApiKey { get; set; }

    public string? Platform { get; set; }

    public bool IsNonSushi { get; set; }

    public string? Description { get; set; }

    public string? Companies { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

