using Counter51.Core.Interfaces;
using Counter51.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace Counter51.Infrastructure.Services;

// Unified service for querying all COUNTER report types
public class ReportQueryService : IReportQueryService
{
    private readonly Counter51DbContext _db;

    public ReportQueryService(Counter51DbContext db)
    {
        _db = db;
    }

    public async Task<List<ReportUsageRecord>> GetUsageAsync(
        string reportType,
        string? vendor = null,
        int? year = null,
        int? startMonth = null,
        int? endMonth = null,
        string? metricType = null,
        CancellationToken ct = default)
    {
        var records = new List<ReportUsageRecord>();

        try
        {
            switch (reportType.ToUpperInvariant())
            {
                // Master Reports
                case "PR":
                    records = await QueryPlatformReportsAsync(vendor, year, startMonth, endMonth, metricType, ct);
                    break;
                case "DR":
                    records = await QueryDatabaseReportsAsync(vendor, year, startMonth, endMonth, metricType, ct);
                    break;
                case "TR":
                    records = await QueryTitleReportsAsync(vendor, year, startMonth, endMonth, metricType, ct);
                    break;
                case "IR":
                    records = await QueryItemReportsAsync(vendor, year, startMonth, endMonth, metricType, ct);
                    break;

                // Platform Standard Views
                case "PR_P1":
                    records = await QueryPrP1Async(vendor, year, startMonth, endMonth, metricType, ct);
                    break;

                // Database Standard Views
                case "DR_D1":
                    records = await QueryDrD1Async(vendor, year, startMonth, endMonth, metricType, ct);
                    break;
                case "DR_D2":
                    records = await QueryDrD2Async(vendor, year, startMonth, endMonth, metricType, ct);
                    break;

                // Title Standard Views - Books
                case "TR_B1":
                    records = await QueryTrB1Async(vendor, year, startMonth, endMonth, metricType, ct);
                    break;
                case "TR_B2":
                    records = await QueryTrB2Async(vendor, year, startMonth, endMonth, metricType, ct);
                    break;
                case "TR_B3":
                    records = await QueryTrB3Async(vendor, year, startMonth, endMonth, metricType, ct);
                    break;

                // Title Standard Views - Journals
                case "TR_J1":
                    records = await QueryTrJ1Async(vendor, year, startMonth, endMonth, metricType, ct);
                    break;
                case "TR_J2":
                    records = await QueryTrJ2Async(vendor, year, startMonth, endMonth, metricType, ct);
                    break;
                case "TR_J3":
                    records = await QueryTrJ3Async(vendor, year, startMonth, endMonth, metricType, ct);
                    break;
                case "TR_J4":
                    records = await QueryTrJ4Async(vendor, year, startMonth, endMonth, metricType, ct);
                    break;

                // Item Standard Views
                case "IR_A1":
                    records = await QueryIrA1Async(vendor, year, startMonth, endMonth, metricType, ct);
                    break;
                case "IR_M1":
                    records = await QueryIrM1Async(vendor, year, startMonth, endMonth, metricType, ct);
                    break;

                default:
                    Log.Warning("Unknown report type: {ReportType}", reportType);
                    break;
            }
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Failed to query {ReportType} reports", reportType);
        }

        return records;
    }

    public async Task<Dictionary<int, long>> GetMonthlyTotalsAsync(
        string reportType,
        string? vendor,
        int year,
        CancellationToken ct = default)
    {
        var records = await GetUsageAsync(reportType, vendor, year, 1, 12, null, ct);
        return records
            .GroupBy(r => r.Month)
            .ToDictionary(g => g.Key, g => g.Sum(r => r.Count));
    }

    public async Task<List<(string Name, long TotalUsage)>> GetTopItemsAsync(
        string reportType,
        string? vendor,
        int year,
        int topN,
        CancellationToken ct = default)
    {
        var records = await GetUsageAsync(reportType, vendor, year, 1, 12, null, ct);
        return records
            .GroupBy(r => r.Name)
            .Select(g => (Name: g.Key, TotalUsage: g.Sum(r => r.Count)))
            .OrderByDescending(x => x.TotalUsage)
            .Take(topN)
            .ToList();
    }

    public async Task<List<string>> GetMetricTypesAsync(string reportType, CancellationToken ct = default)
    {
        var records = await GetUsageAsync(reportType, null, null, null, null, null, ct);
        return records
            .Where(r => !string.IsNullOrEmpty(r.MetricType))
            .Select(r => r.MetricType!)
            .Distinct()
            .OrderBy(m => m)
            .ToList();
    }

    public async Task<List<string>> GetDataTypesAsync(string reportType, CancellationToken ct = default)
    {
        var records = await GetUsageAsync(reportType, null, null, null, null, null, ct);
        return records
            .Where(r => !string.IsNullOrEmpty(r.DataType))
            .Select(r => r.DataType!)
            .Distinct()
            .OrderBy(t => t)
            .ToList();
    }

    public async Task<bool> HasDataAsync(string reportType, CancellationToken ct = default)
    {
        try
        {
            return reportType.ToUpperInvariant() switch
            {
                "PR" => await _db.PlatformReports.AnyAsync(ct),
                "DR" => await _db.DatabaseReports.AnyAsync(ct),
                "TR" => await _db.TitleReports.AnyAsync(ct),
                "IR" => await _db.ItemReports.AnyAsync(ct),
                "PR_P1" => await _db.PlatformUsageReports.AnyAsync(ct),
                "DR_D1" => await _db.DatabaseSearchUsageReports.AnyAsync(ct),
                "DR_D2" => await _db.DatabaseAccessDeniedReports.AnyAsync(ct),
                "TR_B1" => await _db.BookRequestsReports.AnyAsync(ct),
                "TR_B2" => await _db.BookAccessDeniedReports.AnyAsync(ct),
                "TR_B3" => await _db.BookUsageByAccessTypeReports.AnyAsync(ct),
                "TR_J1" => await _db.JournalRequestsReports.AnyAsync(ct),
                "TR_J2" => await _db.JournalAccessDeniedReports.AnyAsync(ct),
                "TR_J3" => await _db.JournalUsageByAccessTypeReports.AnyAsync(ct),
                "TR_J4" => await _db.JournalRequestsByYopReports.AnyAsync(ct),
                "IR_A1" => await _db.ArticleRequestsReports.AnyAsync(ct),
                "IR_M1" => await _db.MultimediaRequestsReports.AnyAsync(ct),
                _ => false
            };
        }
        catch
        {
            return false;
        }
    }

    #region Master Report Queries

    private async Task<List<ReportUsageRecord>> QueryPlatformReportsAsync(
        string? vendor, int? year, int? startMonth, int? endMonth, string? metricType, CancellationToken ct)
    {
        var query = _db.PlatformReports.AsQueryable();
        if (!string.IsNullOrEmpty(vendor)) query = query.Where(r => r.Vendor == vendor);
        if (year.HasValue) query = query.Where(r => r.Year == year.Value);
        if (startMonth.HasValue) query = query.Where(r => r.Month >= startMonth.Value);
        if (endMonth.HasValue) query = query.Where(r => r.Month <= endMonth.Value);
        if (!string.IsNullOrEmpty(metricType)) query = query.Where(r => r.MetricType == metricType);

        return await query.Select(r => new ReportUsageRecord
        {
            ReportType = "PR",
            Vendor = r.Vendor,
            Name = r.Platform,
            DataType = r.DataType,
            MetricType = r.MetricType,
            Year = r.Year,
            Month = r.Month,
            Count = r.Count
        }).ToListAsync(ct);
    }

    private async Task<List<ReportUsageRecord>> QueryDatabaseReportsAsync(
        string? vendor, int? year, int? startMonth, int? endMonth, string? metricType, CancellationToken ct)
    {
        var query = _db.DatabaseReports.AsQueryable();
        if (!string.IsNullOrEmpty(vendor)) query = query.Where(r => r.Vendor == vendor);
        if (year.HasValue) query = query.Where(r => r.Year == year.Value);
        if (startMonth.HasValue) query = query.Where(r => r.Month >= startMonth.Value);
        if (endMonth.HasValue) query = query.Where(r => r.Month <= endMonth.Value);
        if (!string.IsNullOrEmpty(metricType)) query = query.Where(r => r.MetricType == metricType);

        return await query.Select(r => new ReportUsageRecord
        {
            ReportType = "DR",
            Vendor = r.Vendor,
            Name = r.DatabaseName,
            DataType = r.DataType,
            MetricType = r.MetricType,
            Year = r.Year,
            Month = r.Month,
            Count = r.Count
        }).ToListAsync(ct);
    }

    private async Task<List<ReportUsageRecord>> QueryTitleReportsAsync(
        string? vendor, int? year, int? startMonth, int? endMonth, string? metricType, CancellationToken ct)
    {
        var query = _db.TitleReports.AsQueryable();
        if (!string.IsNullOrEmpty(vendor)) query = query.Where(r => r.Vendor == vendor);
        if (year.HasValue) query = query.Where(r => r.Year == year.Value);
        if (startMonth.HasValue) query = query.Where(r => r.Month >= startMonth.Value);
        if (endMonth.HasValue) query = query.Where(r => r.Month <= endMonth.Value);
        if (!string.IsNullOrEmpty(metricType)) query = query.Where(r => r.MetricType == metricType);

        return await query.Select(r => new ReportUsageRecord
        {
            ReportType = "TR",
            Vendor = r.Vendor,
            Name = r.Title,
            DataType = r.DataType,
            MetricType = r.MetricType,
            Year = r.Year,
            Month = r.Month,
            Count = r.Count
        }).ToListAsync(ct);
    }

    private async Task<List<ReportUsageRecord>> QueryItemReportsAsync(
        string? vendor, int? year, int? startMonth, int? endMonth, string? metricType, CancellationToken ct)
    {
        var query = _db.ItemReports.AsQueryable();
        if (!string.IsNullOrEmpty(vendor)) query = query.Where(r => r.Vendor == vendor);
        if (year.HasValue) query = query.Where(r => r.Year == year.Value);
        if (startMonth.HasValue) query = query.Where(r => r.Month >= startMonth.Value);
        if (endMonth.HasValue) query = query.Where(r => r.Month <= endMonth.Value);
        if (!string.IsNullOrEmpty(metricType)) query = query.Where(r => r.MetricType == metricType);

        return await query.Select(r => new ReportUsageRecord
        {
            ReportType = "IR",
            Vendor = r.Vendor,
            Name = r.Item,
            DataType = r.DataType,
            MetricType = r.MetricType,
            Year = r.Year,
            Month = r.Month,
            Count = r.Count
        }).ToListAsync(ct);
    }

    #endregion

    #region Platform Standard Views

    private async Task<List<ReportUsageRecord>> QueryPrP1Async(
        string? vendor, int? year, int? startMonth, int? endMonth, string? metricType, CancellationToken ct)
    {
        var query = _db.PlatformUsageReports.AsQueryable();
        if (!string.IsNullOrEmpty(vendor)) query = query.Where(r => r.Vendor == vendor);
        if (year.HasValue) query = query.Where(r => r.Year == year.Value);
        if (startMonth.HasValue) query = query.Where(r => r.Month >= startMonth.Value);
        if (endMonth.HasValue) query = query.Where(r => r.Month <= endMonth.Value);
        if (!string.IsNullOrEmpty(metricType)) query = query.Where(r => r.MetricType == metricType);

        return await query.Select(r => new ReportUsageRecord
        {
            ReportType = "PR_P1",
            Vendor = r.Vendor,
            Name = r.Platform,
            DataType = null,
            MetricType = r.MetricType,
            Year = r.Year,
            Month = r.Month,
            Count = r.Count
        }).ToListAsync(ct);
    }

    #endregion

    #region Database Standard Views

    private async Task<List<ReportUsageRecord>> QueryDrD1Async(
        string? vendor, int? year, int? startMonth, int? endMonth, string? metricType, CancellationToken ct)
    {
        var query = _db.DatabaseSearchUsageReports.AsQueryable();
        if (!string.IsNullOrEmpty(vendor)) query = query.Where(r => r.Vendor == vendor);
        if (year.HasValue) query = query.Where(r => r.Year == year.Value);
        if (startMonth.HasValue) query = query.Where(r => r.Month >= startMonth.Value);
        if (endMonth.HasValue) query = query.Where(r => r.Month <= endMonth.Value);
        if (!string.IsNullOrEmpty(metricType)) query = query.Where(r => r.MetricType == metricType);

        return await query.Select(r => new ReportUsageRecord
        {
            ReportType = "DR_D1",
            Vendor = r.Vendor,
            Name = r.DatabaseName,
            DataType = null,
            MetricType = r.MetricType,
            Year = r.Year,
            Month = r.Month,
            Count = r.Count
        }).ToListAsync(ct);
    }

    private async Task<List<ReportUsageRecord>> QueryDrD2Async(
        string? vendor, int? year, int? startMonth, int? endMonth, string? metricType, CancellationToken ct)
    {
        var query = _db.DatabaseAccessDeniedReports.AsQueryable();
        if (!string.IsNullOrEmpty(vendor)) query = query.Where(r => r.Vendor == vendor);
        if (year.HasValue) query = query.Where(r => r.Year == year.Value);
        if (startMonth.HasValue) query = query.Where(r => r.Month >= startMonth.Value);
        if (endMonth.HasValue) query = query.Where(r => r.Month <= endMonth.Value);
        if (!string.IsNullOrEmpty(metricType)) query = query.Where(r => r.MetricType == metricType);

        return await query.Select(r => new ReportUsageRecord
        {
            ReportType = "DR_D2",
            Vendor = r.Vendor,
            Name = r.DatabaseName,
            DataType = null,
            MetricType = r.MetricType,
            Year = r.Year,
            Month = r.Month,
            Count = r.Count
        }).ToListAsync(ct);
    }

    #endregion

    #region Title Standard Views - Books

    private async Task<List<ReportUsageRecord>> QueryTrB1Async(
        string? vendor, int? year, int? startMonth, int? endMonth, string? metricType, CancellationToken ct)
    {
        var query = _db.BookRequestsReports.AsQueryable();
        if (!string.IsNullOrEmpty(vendor)) query = query.Where(r => r.Vendor == vendor);
        if (year.HasValue) query = query.Where(r => r.Year == year.Value);
        if (startMonth.HasValue) query = query.Where(r => r.Month >= startMonth.Value);
        if (endMonth.HasValue) query = query.Where(r => r.Month <= endMonth.Value);
        if (!string.IsNullOrEmpty(metricType)) query = query.Where(r => r.MetricType == metricType);

        return await query.Select(r => new ReportUsageRecord
        {
            ReportType = "TR_B1",
            Vendor = r.Vendor,
            Name = r.Title,
            DataType = null,
            MetricType = r.MetricType,
            Year = r.Year,
            Month = r.Month,
            Count = r.Count
        }).ToListAsync(ct);
    }

    private async Task<List<ReportUsageRecord>> QueryTrB2Async(
        string? vendor, int? year, int? startMonth, int? endMonth, string? metricType, CancellationToken ct)
    {
        var query = _db.BookAccessDeniedReports.AsQueryable();
        if (!string.IsNullOrEmpty(vendor)) query = query.Where(r => r.Vendor == vendor);
        if (year.HasValue) query = query.Where(r => r.Year == year.Value);
        if (startMonth.HasValue) query = query.Where(r => r.Month >= startMonth.Value);
        if (endMonth.HasValue) query = query.Where(r => r.Month <= endMonth.Value);
        if (!string.IsNullOrEmpty(metricType)) query = query.Where(r => r.MetricType == metricType);

        return await query.Select(r => new ReportUsageRecord
        {
            ReportType = "TR_B2",
            Vendor = r.Vendor,
            Name = r.Title,
            DataType = null,
            MetricType = r.MetricType,
            Year = r.Year,
            Month = r.Month,
            Count = r.Count
        }).ToListAsync(ct);
    }

    private async Task<List<ReportUsageRecord>> QueryTrB3Async(
        string? vendor, int? year, int? startMonth, int? endMonth, string? metricType, CancellationToken ct)
    {
        var query = _db.BookUsageByAccessTypeReports.AsQueryable();
        if (!string.IsNullOrEmpty(vendor)) query = query.Where(r => r.Vendor == vendor);
        if (year.HasValue) query = query.Where(r => r.Year == year.Value);
        if (startMonth.HasValue) query = query.Where(r => r.Month >= startMonth.Value);
        if (endMonth.HasValue) query = query.Where(r => r.Month <= endMonth.Value);
        if (!string.IsNullOrEmpty(metricType)) query = query.Where(r => r.MetricType == metricType);

        return await query.Select(r => new ReportUsageRecord
        {
            ReportType = "TR_B3",
            Vendor = r.Vendor,
            Name = r.Title,
            DataType = null,
            MetricType = r.MetricType,
            Year = r.Year,
            Month = r.Month,
            Count = r.Count
        }).ToListAsync(ct);
    }

    #endregion

    #region Title Standard Views - Journals

    private async Task<List<ReportUsageRecord>> QueryTrJ1Async(
        string? vendor, int? year, int? startMonth, int? endMonth, string? metricType, CancellationToken ct)
    {
        var query = _db.JournalRequestsReports.AsQueryable();
        if (!string.IsNullOrEmpty(vendor)) query = query.Where(r => r.Vendor == vendor);
        if (year.HasValue) query = query.Where(r => r.Year == year.Value);
        if (startMonth.HasValue) query = query.Where(r => r.Month >= startMonth.Value);
        if (endMonth.HasValue) query = query.Where(r => r.Month <= endMonth.Value);
        if (!string.IsNullOrEmpty(metricType)) query = query.Where(r => r.MetricType == metricType);

        return await query.Select(r => new ReportUsageRecord
        {
            ReportType = "TR_J1",
            Vendor = r.Vendor,
            Name = r.Title,
            DataType = null,
            MetricType = r.MetricType,
            Year = r.Year,
            Month = r.Month,
            Count = r.Count
        }).ToListAsync(ct);
    }

    private async Task<List<ReportUsageRecord>> QueryTrJ2Async(
        string? vendor, int? year, int? startMonth, int? endMonth, string? metricType, CancellationToken ct)
    {
        var query = _db.JournalAccessDeniedReports.AsQueryable();
        if (!string.IsNullOrEmpty(vendor)) query = query.Where(r => r.Vendor == vendor);
        if (year.HasValue) query = query.Where(r => r.Year == year.Value);
        if (startMonth.HasValue) query = query.Where(r => r.Month >= startMonth.Value);
        if (endMonth.HasValue) query = query.Where(r => r.Month <= endMonth.Value);
        if (!string.IsNullOrEmpty(metricType)) query = query.Where(r => r.MetricType == metricType);

        return await query.Select(r => new ReportUsageRecord
        {
            ReportType = "TR_J2",
            Vendor = r.Vendor,
            Name = r.Title,
            DataType = null,
            MetricType = r.MetricType,
            Year = r.Year,
            Month = r.Month,
            Count = r.Count
        }).ToListAsync(ct);
    }

    private async Task<List<ReportUsageRecord>> QueryTrJ3Async(
        string? vendor, int? year, int? startMonth, int? endMonth, string? metricType, CancellationToken ct)
    {
        var query = _db.JournalUsageByAccessTypeReports.AsQueryable();
        if (!string.IsNullOrEmpty(vendor)) query = query.Where(r => r.Vendor == vendor);
        if (year.HasValue) query = query.Where(r => r.Year == year.Value);
        if (startMonth.HasValue) query = query.Where(r => r.Month >= startMonth.Value);
        if (endMonth.HasValue) query = query.Where(r => r.Month <= endMonth.Value);
        if (!string.IsNullOrEmpty(metricType)) query = query.Where(r => r.MetricType == metricType);

        return await query.Select(r => new ReportUsageRecord
        {
            ReportType = "TR_J3",
            Vendor = r.Vendor,
            Name = r.Title,
            DataType = null,
            MetricType = r.MetricType,
            Year = r.Year,
            Month = r.Month,
            Count = r.Count
        }).ToListAsync(ct);
    }

    private async Task<List<ReportUsageRecord>> QueryTrJ4Async(
        string? vendor, int? year, int? startMonth, int? endMonth, string? metricType, CancellationToken ct)
    {
        var query = _db.JournalRequestsByYopReports.AsQueryable();
        if (!string.IsNullOrEmpty(vendor)) query = query.Where(r => r.Vendor == vendor);
        if (year.HasValue) query = query.Where(r => r.Year == year.Value);
        if (startMonth.HasValue) query = query.Where(r => r.Month >= startMonth.Value);
        if (endMonth.HasValue) query = query.Where(r => r.Month <= endMonth.Value);
        if (!string.IsNullOrEmpty(metricType)) query = query.Where(r => r.MetricType == metricType);

        return await query.Select(r => new ReportUsageRecord
        {
            ReportType = "TR_J4",
            Vendor = r.Vendor,
            Name = r.Title,
            DataType = null,
            MetricType = r.MetricType,
            Year = r.Year,
            Month = r.Month,
            Count = r.Count
        }).ToListAsync(ct);
    }

    #endregion

    #region Item Standard Views

    private async Task<List<ReportUsageRecord>> QueryIrA1Async(
        string? vendor, int? year, int? startMonth, int? endMonth, string? metricType, CancellationToken ct)
    {
        var query = _db.ArticleRequestsReports.AsQueryable();
        if (!string.IsNullOrEmpty(vendor)) query = query.Where(r => r.Vendor == vendor);
        if (year.HasValue) query = query.Where(r => r.Year == year.Value);
        if (startMonth.HasValue) query = query.Where(r => r.Month >= startMonth.Value);
        if (endMonth.HasValue) query = query.Where(r => r.Month <= endMonth.Value);
        if (!string.IsNullOrEmpty(metricType)) query = query.Where(r => r.MetricType == metricType);

        return await query.Select(r => new ReportUsageRecord
        {
            ReportType = "IR_A1",
            Vendor = r.Vendor,
            Name = r.Item,
            DataType = null,
            MetricType = r.MetricType,
            Year = r.Year,
            Month = r.Month,
            Count = r.Count
        }).ToListAsync(ct);
    }

    private async Task<List<ReportUsageRecord>> QueryIrM1Async(
        string? vendor, int? year, int? startMonth, int? endMonth, string? metricType, CancellationToken ct)
    {
        var query = _db.MultimediaRequestsReports.AsQueryable();
        if (!string.IsNullOrEmpty(vendor)) query = query.Where(r => r.Vendor == vendor);
        if (year.HasValue) query = query.Where(r => r.Year == year.Value);
        if (startMonth.HasValue) query = query.Where(r => r.Month >= startMonth.Value);
        if (endMonth.HasValue) query = query.Where(r => r.Month <= endMonth.Value);
        if (!string.IsNullOrEmpty(metricType)) query = query.Where(r => r.MetricType == metricType);

        return await query.Select(r => new ReportUsageRecord
        {
            ReportType = "IR_M1",
            Vendor = r.Vendor,
            Name = r.Item,
            DataType = null,
            MetricType = r.MetricType,
            Year = r.Year,
            Month = r.Month,
            Count = r.Count
        }).ToListAsync(ct);
    }

    #endregion
}

