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
/// EF Core implementation of Database Report repository
/// </summary>
public class DatabaseReportRepository : IDatabaseReportRepository
{
    private readonly Counter51DbContext _db;

    public DatabaseReportRepository(Counter51DbContext db)
    {
        _db = db;
    }

    public async Task<IReadOnlyList<DatabaseReport>> GetAsync(
        string? vendor = null,
        int? year = null,
        int? startMonth = null,
        int? endMonth = null,
        string? metricType = null,
        CancellationToken ct = default)
    {
        var query = _db.DatabaseReports.AsQueryable();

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
            .ThenBy(r => r.DatabaseName)
            .ThenBy(r => r.Year)
            .ThenBy(r => r.Month)
            .AsNoTracking()
            .ToListAsync(ct);
    }

    public async Task AddRangeAsync(IEnumerable<DatabaseReport> records, CancellationToken ct = default)
    {
        await _db.DatabaseReports.AddRangeAsync(records, ct);
        await _db.SaveChangesAsync(ct);
    }

    public async Task DeleteByFileAsync(string fileName, CancellationToken ct = default)
    {
        await _db.DatabaseReports
            .Where(r => r.FileName == fileName)
            .ExecuteDeleteAsync(ct);
    }

    public async Task<IReadOnlyList<string>> GetDistinctVendorsAsync(CancellationToken ct = default)
    {
        return await _db.DatabaseReports
            .Select(r => r.Vendor)
            .Distinct()
            .OrderBy(v => v)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<string>> GetDistinctNamesAsync(string vendor, CancellationToken ct = default)
    {
        return await GetDistinctDatabasesAsync(vendor, ct);
    }

    public async Task<IReadOnlyList<string>> GetDistinctDatabasesAsync(string vendor, CancellationToken ct = default)
    {
        return await _db.DatabaseReports
            .Where(r => r.Vendor == vendor)
            .Select(r => r.DatabaseName)
            .Distinct()
            .OrderBy(d => d)
            .ToListAsync(ct);
    }
}

