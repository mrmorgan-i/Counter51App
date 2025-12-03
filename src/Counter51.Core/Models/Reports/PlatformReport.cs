namespace Counter51.Core.Models.Reports;

/// <summary>
/// Platform Report (PR) usage record
/// </summary>
public class PlatformReport
{
    public int Id { get; set; }

    public required string Vendor { get; set; }
    public required string Platform { get; set; }

    public string? DataType { get; set; }
    public string? AccessMethod { get; set; }

    public required string MetricType { get; set; }
    public int Year { get; set; }
    public int Month { get; set; }
    public int Count { get; set; }

    public required string FileName { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

