using Counter51.Core.Enums;

namespace Counter51.Core.Models;

/// <summary>
/// Cost entry for tracking subscription/licensing costs
/// </summary>
public class CostEntry
{
    public int Id { get; set; }

    public ReportType ReportType { get; set; }

    public required string Vendor { get; set; }

    public required string Name { get; set; }

    public int Year { get; set; }
    public int Month { get; set; }

    public decimal CostInOriginalCurrency { get; set; }

    public required string OriginalCurrency { get; set; }

    public decimal CostInLocalCurrency { get; set; }

    public decimal CostInLocalCurrencyWithTax { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

