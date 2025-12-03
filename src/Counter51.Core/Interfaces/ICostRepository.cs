using Counter51.Core.Enums;
using Counter51.Core.Models;

namespace Counter51.Core.Interfaces;

/// <summary>
/// Repository for cost entry operations
/// </summary>
public interface ICostRepository
{
    Task<IReadOnlyList<CostEntry>> GetAsync(
        ReportType? reportType = null,
        string? vendor = null,
        string? name = null,
        int? year = null,
        CancellationToken ct = default);

    Task<CostEntry?> GetByIdAsync(int id, CancellationToken ct = default);

    Task<CostEntry> UpsertAsync(CostEntry entry, CancellationToken ct = default);

    Task DeleteAsync(int id, CancellationToken ct = default);

    Task DeleteRangeAsync(
        ReportType reportType,
        string vendor,
        string name,
        int startYear,
        int startMonth,
        int endYear,
        int endMonth,
        CancellationToken ct = default);

    Task<IReadOnlyList<string>> GetDistinctNamesAsync(
        ReportType reportType,
        string vendor,
        CancellationToken ct = default);
}

