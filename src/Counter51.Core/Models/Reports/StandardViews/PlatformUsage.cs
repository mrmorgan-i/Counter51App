namespace Counter51.Core.Models.Reports.StandardViews;

/// <summary>
/// PR_P1 - Platform Usage
/// Platform-level usage broken down by metric type.
/// Metrics: Searches_Platform, Total_Item_Requests, Unique_Item_Requests, Unique_Title_Requests
/// </summary>
public class PlatformUsage
{
    public int Id { get; set; }

    public required string Vendor { get; set; }
    public required string Platform { get; set; }

    public required string MetricType { get; set; }
    public int Year { get; set; }
    public int Month { get; set; }
    public int Count { get; set; }

    public required string FileName { get; set; }
    public DateTime ImportedAt { get; set; } = DateTime.UtcNow;
}

