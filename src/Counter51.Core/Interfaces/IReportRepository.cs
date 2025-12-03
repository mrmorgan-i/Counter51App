using Counter51.Core.Enums;
using Counter51.Core.Models.Reports;

namespace Counter51.Core.Interfaces;

/// <summary>
/// Generic repository for report operations
/// </summary>
public interface IReportRepository<T> where T : class
{
    Task<IReadOnlyList<T>> GetAsync(
        string? vendor = null,
        int? year = null,
        int? startMonth = null,
        int? endMonth = null,
        string? metricType = null,
        CancellationToken ct = default);

    Task AddRangeAsync(IEnumerable<T> records, CancellationToken ct = default);

    Task DeleteByFileAsync(string fileName, CancellationToken ct = default);

    Task<IReadOnlyList<string>> GetDistinctVendorsAsync(CancellationToken ct = default);

    Task<IReadOnlyList<string>> GetDistinctNamesAsync(string vendor, CancellationToken ct = default);
}

// Repository for Platform Reports
public interface IPlatformReportRepository : IReportRepository<PlatformReport>
{
    Task<IReadOnlyList<string>> GetDistinctPlatformsAsync(string vendor, CancellationToken ct = default);
}

// Repository for Database Reports
public interface IDatabaseReportRepository : IReportRepository<DatabaseReport>
{
    Task<IReadOnlyList<string>> GetDistinctDatabasesAsync(string vendor, CancellationToken ct = default);
}

// Repository for Title Reports
public interface ITitleReportRepository : IReportRepository<TitleReport>
{
    Task<IReadOnlyList<string>> GetDistinctTitlesAsync(string vendor, CancellationToken ct = default);
}

// Repository for Item Reports
public interface IItemReportRepository : IReportRepository<ItemReport>
{
    Task<IReadOnlyList<string>> GetDistinctItemsAsync(string vendor, CancellationToken ct = default);
}

