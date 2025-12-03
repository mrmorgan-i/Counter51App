namespace Counter51.Core.Models.Reports;

/// <summary>
/// Item Report (IR) usage record
/// </summary>
public class ItemReport
{
    public int Id { get; set; }

    public required string Vendor { get; set; }
    public required string Item { get; set; }
    public string? Publisher { get; set; }
    public string? PublisherId { get; set; }
    public required string Platform { get; set; }

    // Item metadata
    public string? Authors { get; set; }
    public string? PublicationDate { get; set; }
    public string? ArticleVersion { get; set; }

    // Identifiers
    public string? Doi { get; set; }
    public string? ProprietaryId { get; set; }
    public string? Isbn { get; set; }
    public string? PrintIssn { get; set; }
    public string? OnlineIssn { get; set; }
    public string? Uri { get; set; }

    // Parent item info
    public string? ParentTitle { get; set; }
    public string? ParentAuthors { get; set; }
    public string? ParentPublicationDate { get; set; }
    public string? ParentArticleVersion { get; set; }
    public string? ParentDataType { get; set; }
    public string? ParentDoi { get; set; }
    public string? ParentProprietaryId { get; set; }
    public string? ParentIsbn { get; set; }
    public string? ParentPrintIssn { get; set; }
    public string? ParentOnlineIssn { get; set; }
    public string? ParentUri { get; set; }

    // Attributes
    public string? DataType { get; set; }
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

