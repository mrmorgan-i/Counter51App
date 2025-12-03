namespace Counter51.Core.Models.Reports;

/// <summary>
/// Database Report (DR) usage record
/// </summary>
public class DatabaseReport
{
    public int Id { get; set; }

    public required string Vendor { get; set; }
    public required string DatabaseName { get; set; }
    public string? Publisher { get; set; }
    public string? PublisherId { get; set; }
    public required string Platform { get; set; }
    public string? ProprietaryId { get; set; }

    public string? DataType { get; set; }
    public string? AccessMethod { get; set; }

    public required string MetricType { get; set; }
    public int Year { get; set; }
    public int Month { get; set; }
    public int Count { get; set; }

    public required string FileName { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

