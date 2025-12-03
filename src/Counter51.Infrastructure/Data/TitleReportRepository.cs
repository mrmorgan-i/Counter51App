using Counter51.Core.Interfaces;
using Counter51.Core.Models.Reports;
using Microsoft.EntityFrameworkCore;

namespace Counter51.Infrastructure.Data;

/// <summary>
/// EF Core implementation of Title Report repository
/// </summary>
public class TitleReportRepository : ITitleReportRepository
{
    private readonly Counter51DbContext _db;

    public TitleReportRepository(Counter51DbContext db)
    {
        _db = db;
    }

    public async Task<IReadOnlyList<TitleReport>> GetAsync(
        string? vendor = null,
        int? year = null,
        int? startMonth = null,
        int? endMonth = null,
        string? metricType = null,
        CancellationToken ct = default)
    {
        var query = _db.TitleReports.AsQueryable();

        if (!string.IsNullOrWhiteSpace(vendor))
            query = query.Where(r => r.Vendor == vendor);

        if (year.HasValue)
            query = query.Where(r => r.Year == year.Value);

        if (startMonth.HasValue)
            query = query.Where(r => r.Month >= startMonth.Value);

        if (endMonth.HasValue)
            query = query.Where(r => r.Month <= endMonth.Value);

        if (!string.IsNullOrWhiteSpace(metricType))
            query = query.Where(r => r.MetricType == metricType);

        return await query
            .OrderBy(r => r.Vendor)
            .ThenBy(r => r.Title)
            .ThenBy(r => r.Year)
            .ThenBy(r => r.Month)
            .AsNoTracking()
            .ToListAsync(ct);
    }

    public async Task AddRangeAsync(IEnumerable<TitleReport> records, CancellationToken ct = default)
    {
        await _db.TitleReports.AddRangeAsync(records, ct);
        await _db.SaveChangesAsync(ct);
    }

    public async Task DeleteByFileAsync(string fileName, CancellationToken ct = default)
    {
        await _db.TitleReports
            .Where(r => r.FileName == fileName)
            .ExecuteDeleteAsync(ct);
    }

    public async Task<IReadOnlyList<string>> GetDistinctVendorsAsync(CancellationToken ct = default)
    {
        return await _db.TitleReports
            .Select(r => r.Vendor)
            .Distinct()
            .OrderBy(v => v)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<string>> GetDistinctNamesAsync(string vendor, CancellationToken ct = default)
    {
        return await GetDistinctTitlesAsync(vendor, ct);
    }

    public async Task<IReadOnlyList<string>> GetDistinctTitlesAsync(string vendor, CancellationToken ct = default)
    {
        return await _db.TitleReports
            .Where(r => r.Vendor == vendor)
            .Select(r => r.Title)
            .Distinct()
            .OrderBy(t => t)
            .ToListAsync(ct);
    }
}

