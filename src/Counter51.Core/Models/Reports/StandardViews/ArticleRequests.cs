namespace Counter51.Core.Models.Reports.StandardViews;

/// <summary>
/// IR_A1 - Journal Article Requests
/// Requests for individual journal articles.
/// Metrics: Total_Item_Requests, Unique_Item_Requests
/// </summary>
public class ArticleRequests
{
    public int Id { get; set; }

    public required string Vendor { get; set; }
    public required string Item { get; set; }
    public string? Publisher { get; set; }
    public string? PublisherId { get; set; }
    public required string Platform { get; set; }

    public string? Authors { get; set; }
    public string? PublicationDate { get; set; }
    public string? ArticleVersion { get; set; }

    // Item identifiers
    public string? Doi { get; set; }
    public string? ProprietaryId { get; set; }
    public string? PrintIssn { get; set; }
    public string? OnlineIssn { get; set; }
    public string? Uri { get; set; }

    // Parent (journal) info
    public string? ParentTitle { get; set; }
    public string? ParentAuthors { get; set; }
    public string? ParentArticleVersion { get; set; }
    public string? ParentDoi { get; set; }
    public string? ParentProprietaryId { get; set; }
    public string? ParentPrintIssn { get; set; }
    public string? ParentOnlineIssn { get; set; }
    public string? ParentUri { get; set; }

    public string? Yop { get; set; }

    public required string MetricType { get; set; }
    public int Year { get; set; }
    public int Month { get; set; }
    public int Count { get; set; }

    public required string FileName { get; set; }
    public DateTime ImportedAt { get; set; } = DateTime.UtcNow;
}

