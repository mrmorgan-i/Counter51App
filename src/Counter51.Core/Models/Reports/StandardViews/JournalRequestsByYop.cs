namespace Counter51.Core.Models.Reports.StandardViews;

/// <summary>
/// TR_J4 - Journal Requests by YOP (Year of Publication)
/// Journal requests broken down by year of publication.
/// Metrics: Total_Item_Requests, Unique_Item_Requests
/// </summary>
public class JournalRequestsByYop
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
    public string? PrintIssn { get; set; }
    public string? OnlineIssn { get; set; }
    public string? Uri { get; set; }

    public string? Yop { get; set; }

    public required string MetricType { get; set; }
    public int Year { get; set; }
    public int Month { get; set; }
    public int Count { get; set; }

    public required string FileName { get; set; }
    public DateTime ImportedAt { get; set; } = DateTime.UtcNow;
}

