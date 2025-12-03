namespace Counter51.Core.Models.Reports;

/// <summary>
/// Title Report (TR) usage record
/// </summary>
public class TitleReport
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

    // Attributes
    public string? DataType { get; set; }
    public string? SectionType { get; set; }
    public string? Yop { get; set; }
    public string? AccessType { get; set; }
    public string? AccessMethod { get; set; }

    public required string MetricType { get; set; }
    public int Year { get; set; }
    public int Month { get; set; }
    public int Count { get; set; }

    public required string FileName { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

