using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Counter51.Core.Interfaces;
using Counter51.Core.Models.Reports;
using Microsoft.EntityFrameworkCore;

namespace Counter51.Infrastructure.Data;

/// <summary>
/// EF Core implementation of Platform Report repository
/// </summary>
public class PlatformReportRepository : IPlatformReportRepository
{
    private readonly Counter51DbContext _db;

    public PlatformReportRepository(Counter51DbContext db)
    {
        _db = db;
    }

    public async Task<IReadOnlyList<PlatformReport>> GetAsync(
        string? vendor = null,
        int? year = null,
        int? startMonth = null,
        int? endMonth = null,
        string? metricType = null,
        CancellationToken ct = default)
    {
        var query = _db.PlatformReports.AsQueryable();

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
            .ThenBy(r => r.Platform)
            .ThenBy(r => r.Year)
            .ThenBy(r => r.Month)
            .AsNoTracking()
            .ToListAsync(ct);
    }

    public async Task AddRangeAsync(IEnumerable<PlatformReport> records, CancellationToken ct = default)
    {
        await _db.PlatformReports.AddRangeAsync(records, ct);
        await _db.SaveChangesAsync(ct);
    }

    public async Task DeleteByFileAsync(string fileName, CancellationToken ct = default)
    {
        await _db.PlatformReports
            .Where(r => r.FileName == fileName)
            .ExecuteDeleteAsync(ct);
    }

    public async Task<IReadOnlyList<string>> GetDistinctVendorsAsync(CancellationToken ct = default)
    {
        return await _db.PlatformReports
            .Select(r => r.Vendor)
            .Distinct()
            .OrderBy(v => v)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<string>> GetDistinctNamesAsync(string vendor, CancellationToken ct = default)
    {
        return await GetDistinctPlatformsAsync(vendor, ct);
    }

    public async Task<IReadOnlyList<string>> GetDistinctPlatformsAsync(string vendor, CancellationToken ct = default)
    {
        return await _db.PlatformReports
            .Where(r => r.Vendor == vendor)
            .Select(r => r.Platform)
            .Distinct()
            .OrderBy(p => p)
            .ToListAsync(ct);
    }
}

