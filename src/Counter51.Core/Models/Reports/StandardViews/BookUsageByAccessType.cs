namespace Counter51.Core.Models.Reports.StandardViews;

/// <summary>
/// TR_B3 - Book Usage by Access Type
/// Book usage broken down by access type (Controlled, OA_Gold, etc).
/// Metrics: Total_Item_Investigations, Total_Item_Requests, Unique_Item_Investigations, 
///          Unique_Item_Requests, Unique_Title_Investigations, Unique_Title_Requests
/// </summary>
public class BookUsageByAccessType
{
    public int Id { get; set; }

    public required string Vendor { get; set; }
    public required string Title { get; set; }
    public string? Publisher { get; set; }
    public string? PublisherId { get; set; }
    public required string Platform { get; set; }

    // Identifiers
    public string? Doi { get; set; }
    public string? ProprietaryId { get; set; }
    public string? Isbn { get; set; }
    public string? PrintIssn { get; set; }
    public string? OnlineIssn { get; set; }
    public string? Uri { get; set; }

    public string? Yop { get; set; }
    public string? AccessType { get; set; }

    public required string MetricType { get; set; }
    public int Year { get; set; }
    public int Month { get; set; }
    public int Count { get; set; }

    public required string FileName { get; set; }
    public DateTime ImportedAt { get; set; } = DateTime.UtcNow;
}

