using Counter51.Core.Constants;

namespace Counter51.Core.Interfaces;

/// <summary>
/// Unified interface for querying all COUNTER report types
/// </summary>
public interface IReportQueryService
{
    // Get aggregated usage data for any report type
    Task<List<ReportUsageRecord>> GetUsageAsync(
        string reportType,
        string? vendor = null,
        int? year = null,
        int? startMonth = null,
        int? endMonth = null,
        string? metricType = null,
        CancellationToken ct = default);

    // Get monthly totals for charts
    Task<Dictionary<int, long>> GetMonthlyTotalsAsync(
        string reportType,
        string? vendor,
        int year,
        CancellationToken ct = default);

    // Get top N items by usage
    Task<List<(string Name, long TotalUsage)>> GetTopItemsAsync(
        string reportType,
        string? vendor,
        int year,
        int topN,
        CancellationToken ct = default);

    Task<List<string>> GetMetricTypesAsync(string reportType, CancellationToken ct = default);

    Task<List<string>> GetDataTypesAsync(string reportType, CancellationToken ct = default);

    Task<bool> HasDataAsync(string reportType, CancellationToken ct = default);
}

// Unified record for report usage data across all report types
public class ReportUsageRecord
{
    public required string ReportType { get; init; }
    public required string Vendor { get; init; }
    public required string Name { get; init; }
    public string? DataType { get; init; }
    public string? MetricType { get; init; }
    public int Year { get; init; }
    public int Month { get; init; }
    public long Count { get; init; }
}

