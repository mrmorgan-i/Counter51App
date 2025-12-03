namespace Counter51.Core.Models.Reports.StandardViews;

/// <summary>
/// DR_D1 - Database Search and Item Usage
/// Search and request activity for databases.
/// Metrics: Searches_Automated, Searches_Federated, Searches_Regular, Total_Item_Investigations, Total_Item_Requests
/// </summary>
public class DatabaseSearchUsage
{
    public int Id { get; set; }

    public required string Vendor { get; set; }
    public required string DatabaseName { get; set; }
    public string? Publisher { get; set; }
    public string? PublisherId { get; set; }
    public required string Platform { get; set; }
    public string? ProprietaryId { get; set; }

    public required string MetricType { get; set; }
    public int Year { get; set; }
    public int Month { get; set; }
    public int Count { get; set; }

    public required string FileName { get; set; }
    public DateTime ImportedAt { get; set; } = DateTime.UtcNow;
}

