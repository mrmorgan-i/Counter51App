using Counter51.Core.Enums;
using Counter51.Core.Interfaces;
using Counter51.Core.Models;
using Microsoft.EntityFrameworkCore;

namespace Counter51.Infrastructure.Data;

/// <summary>
/// EF Core implementation of cost repository
/// </summary>
public class CostRepository : ICostRepository
{
    private readonly Counter51DbContext _db;

    public CostRepository(Counter51DbContext db)
    {
        _db = db;
    }

    public async Task<IReadOnlyList<CostEntry>> GetAsync(
        ReportType? reportType = null,
        string? vendor = null,
        string? name = null,
        int? year = null,
        CancellationToken ct = default)
    {
        var query = _db.Costs.AsQueryable();

        if (reportType.HasValue)
            query = query.Where(c => c.ReportType == reportType.Value);

        if (!string.IsNullOrWhiteSpace(vendor))
            query = query.Where(c => c.Vendor == vendor);

        if (!string.IsNullOrWhiteSpace(name))
            query = query.Where(c => c.Name == name);

        if (year.HasValue)
            query = query.Where(c => c.Year == year.Value);

        return await query
            .OrderBy(c => c.Vendor)
            .ThenBy(c => c.Name)
            .ThenBy(c => c.Year)
            .ThenBy(c => c.Month)
            .AsNoTracking()
            .ToListAsync(ct);
    }

    public async Task<CostEntry?> GetByIdAsync(int id, CancellationToken ct = default)
    {
        return await _db.Costs.FindAsync([id], ct);
    }

    public async Task<CostEntry> UpsertAsync(CostEntry entry, CancellationToken ct = default)
    {
        var existing = await _db.Costs
            .FirstOrDefaultAsync(c =>
                c.ReportType == entry.ReportType &&
                c.Vendor == entry.Vendor &&
                c.Name == entry.Name &&
                c.Year == entry.Year &&
                c.Month == entry.Month, ct);

        if (existing is null)
        {
            entry.CreatedAt = DateTime.UtcNow;
            entry.UpdatedAt = DateTime.UtcNow;
            _db.Costs.Add(entry);
        }
        else
        {
            existing.CostInOriginalCurrency = entry.CostInOriginalCurrency;
            existing.OriginalCurrency = entry.OriginalCurrency;
            existing.CostInLocalCurrency = entry.CostInLocalCurrency;
            existing.CostInLocalCurrencyWithTax = entry.CostInLocalCurrencyWithTax;
            existing.UpdatedAt = DateTime.UtcNow;
        }

        await _db.SaveChangesAsync(ct);
        return existing ?? entry;
    }

    public async Task DeleteAsync(int id, CancellationToken ct = default)
    {
        var entry = await _db.Costs.FindAsync([id], ct);
        if (entry is not null)
        {
            _db.Costs.Remove(entry);
            await _db.SaveChangesAsync(ct);
        }
    }

    public async Task DeleteRangeAsync(
        ReportType reportType,
        string vendor,
        string name,
        int startYear,
        int startMonth,
        int endYear,
        int endMonth,
        CancellationToken ct = default)
    {
        // Calculate range as year*12+month for comparison
        var startValue = startYear * 12 + startMonth;
        var endValue = endYear * 12 + endMonth;

        await _db.Costs
            .Where(c =>
                c.ReportType == reportType &&
                c.Vendor == vendor &&
                c.Name == name &&
                (c.Year * 12 + c.Month) >= startValue &&
                (c.Year * 12 + c.Month) <= endValue)
            .ExecuteDeleteAsync(ct);
    }

    public async Task<IReadOnlyList<string>> GetDistinctNamesAsync(
        ReportType reportType,
        string vendor,
        CancellationToken ct = default)
    {
        return await _db.Costs
            .Where(c => c.ReportType == reportType && c.Vendor == vendor)
            .Select(c => c.Name)
            .Distinct()
            .OrderBy(n => n)
            .ToListAsync(ct);
    }
}

