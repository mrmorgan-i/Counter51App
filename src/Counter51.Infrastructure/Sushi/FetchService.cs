using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Counter51.Core.Models;
using Counter51.Core.Models.Reports;
using Counter51.Infrastructure.Data;
using Counter51.Infrastructure.Import;
using Counter51.Infrastructure.Parsing;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace Counter51.Infrastructure.Sushi;

/// <summary>
/// Service for fetching COUNTER reports via SUSHI
/// </summary>
public class FetchService : IDisposable
{
    private readonly Counter51DbContext _db;
    private readonly SushiClient _sushiClient;
    private readonly JsonToTsvConverter _converter;
    private readonly ImportService _importService;
    private bool _disposed;
    
    private readonly Dictionary<string, DateTime> _vendorLastRequest = new();
    private readonly object _rateLimitLock = new();
    public string OutputDirectory { get; set; }
    public int RequestIntervalMs { get; set; } = 3000;

    public int ConcurrentVendors { get; set; } = 3;

    public int ConcurrentReports { get; set; } = 2;

    public FetchService(Counter51DbContext db, int timeoutSeconds = 120, string? userAgent = null)
    {
        _db = db;
        _sushiClient = new SushiClient(timeoutSeconds, userAgent);
        _converter = new JsonToTsvConverter();
        _importService = new ImportService(db);

        OutputDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            "Counter51", "yearly_files");
    }

    // Fetch reports for multiple vendors with parallel processing
    public async Task<List<FetchResult>> FetchAsync(
        IEnumerable<Vendor> vendors,
        IEnumerable<string> reportTypes,
        DateTime beginDate,
        DateTime endDate,
        bool skipExisting = false,
        bool importToDatabase = false,
        IProgress<FetchProgress>? progress = null,
        CancellationToken ct = default)
    {
        var results = new System.Collections.Concurrent.ConcurrentBag<FetchResult>();
        var vendorList = vendors.Where(v => !v.IsNonSushi && !string.IsNullOrWhiteSpace(v.BaseUrl)).ToList();
        var reportTypeList = reportTypes.ToList();

        var operationsByVendor = new Dictionary<string, List<(Vendor Vendor, string ReportType, DateTime Begin, DateTime End, bool Skipped)>>();

        foreach (var vendor in vendorList)
        {
            var vendorOps = new List<(Vendor, string, DateTime, DateTime, bool)>();
            
            foreach (var reportType in reportTypeList)
            {
                if (skipExisting)
                {
                    var monthsToFetch = await GetMissingMonthsAsync(vendor.Name, reportType, beginDate, endDate, ct);
                    
                    if (monthsToFetch.Count == 0)
                    {
                        vendorOps.Add((vendor, reportType, beginDate, endDate, true));
                    }
                    else
                    {
                        var ranges = GroupConsecutiveMonths(monthsToFetch);
                        foreach (var range in ranges)
                        {
                            vendorOps.Add((vendor, reportType, range.Begin, range.End, false));
                        }
                    }
                }
                else
                {
                    vendorOps.Add((vendor, reportType, beginDate, endDate, false));
                }
            }
            
            operationsByVendor[vendor.Name] = vendorOps;
        }

        var allOperations = operationsByVendor.Values.SelectMany(x => x).ToList();
        var totalOperations = allOperations.Count;
        var completedOperations = 0;

        Log.Information("Starting parallel fetch: {VendorCount} vendors, {OpCount} operations (concurrent: {CV} vendors, {CR} reports)",
            vendorList.Count, totalOperations, ConcurrentVendors, ConcurrentReports);

        // Semaphore to limit concurrent vendors
        using var vendorSemaphore = new SemaphoreSlim(ConcurrentVendors);
        
        // Process vendors in parallel
        var vendorTasks = operationsByVendor.Select(async kvp =>
        {
            await vendorSemaphore.WaitAsync(ct);
            try
            {
                var vendorName = kvp.Key;
                var vendorOperations = kvp.Value;
                
                // Semaphore to limit concurrent reports per vendor
                using var reportSemaphore = new SemaphoreSlim(ConcurrentReports);
                
                // Process reports for this vendor in parallel
                var reportTasks = vendorOperations.Select(async op =>
                {
                    await reportSemaphore.WaitAsync(ct);
                    try
                    {
                        ct.ThrowIfCancellationRequested();
                        
                        // Apply per-vendor rate limiting
                        await ApplyRateLimitAsync(op.Vendor.Name, ct);
                        
                        var opNum = Interlocked.Increment(ref completedOperations);
                        
                        if (op.Skipped)
                        {
                            var skippedResult = new FetchResult
                            {
                                VendorName = op.Vendor.Name,
                                ReportType = op.ReportType,
                                BeginDate = op.Begin,
                                EndDate = op.End,
                                Success = true,
                                Skipped = true,
                                Message = "Skipped - data already exists in database"
                            };
                            results.Add(skippedResult);
                            
                            progress?.Report(new FetchProgress
                            {
                                CurrentOperation = opNum,
                                TotalOperations = totalOperations,
                                VendorName = op.Vendor.Name,
                                ReportType = op.ReportType,
                                Status = "Skipped (already exists)"
                            });
                            return;
                        }

                        progress?.Report(new FetchProgress
                        {
                            CurrentOperation = opNum,
                            TotalOperations = totalOperations,
                            VendorName = op.Vendor.Name,
                            ReportType = op.ReportType,
                            Status = "Fetching..."
                        });

                        var result = await FetchSingleReportAsync(op.Vendor, op.ReportType, op.Begin, op.End, ct);
                        
                        // Auto-import to database if requested
                        if (importToDatabase && result.Success && !string.IsNullOrEmpty(result.TsvFilePath))
                        {
                            try
                            {
                                var importResult = await _importService.ImportTsvAsync(
                                    result.TsvFilePath, 
                                    op.Vendor.Name, 
                                    ct);
                                
                                if (importResult.Success)
                                {
                                    result.ImportedToDatabase = true;
                                    result.RecordsImported = importResult.RecordsImported;
                                    Log.Information("Auto-imported {ReportType} from {Vendor} ({Count} records)", 
                                        op.ReportType, op.Vendor.Name, importResult.RecordsImported);
                                }
                            }
                            catch (Exception ex)
                            {
                                Log.Warning(ex, "Auto-import exception for {ReportType} from {Vendor}", 
                                    op.ReportType, op.Vendor.Name);
                            }
                        }

                        results.Add(result);
                        
                        progress?.Report(new FetchProgress
                        {
                            CurrentOperation = opNum,
                            TotalOperations = totalOperations,
                            VendorName = op.Vendor.Name,
                            ReportType = op.ReportType,
                            Status = result.Success ? $"Saved {Path.GetFileName(result.TsvFilePath)}" : $"Error: {result.Error}"
                        });
                    }
                    finally
                    {
                        reportSemaphore.Release();
                    }
                });
                
                await Task.WhenAll(reportTasks);
            }
            finally
            {
                vendorSemaphore.Release();
            }
        });

        await Task.WhenAll(vendorTasks);

        return results.ToList();
    }

    // Apply per-vendor rate limiting to avoid overwhelming a single vendor
    private async Task ApplyRateLimitAsync(string vendorName, CancellationToken ct)
    {
        DateTime lastRequest;
        lock (_rateLimitLock)
        {
            _vendorLastRequest.TryGetValue(vendorName, out lastRequest);
        }

        var elapsed = DateTime.UtcNow - lastRequest;
        var waitTime = TimeSpan.FromMilliseconds(RequestIntervalMs) - elapsed;

        if (waitTime > TimeSpan.Zero)
        {
            Log.Debug("Rate limiting {Vendor}: waiting {Ms}ms", vendorName, waitTime.TotalMilliseconds);
            await Task.Delay(waitTime, ct);
        }

        lock (_rateLimitLock)
        {
            _vendorLastRequest[vendorName] = DateTime.UtcNow;
        }
    }

    // Get list of months that don't have data in the database
    private async Task<List<(int Year, int Month)>> GetMissingMonthsAsync(
        string vendorName,
        string reportType,
        DateTime beginDate,
        DateTime endDate,
        CancellationToken ct)
    {
        // Generate all months in range
        var allMonths = new List<(int Year, int Month)>();
        var current = new DateTime(beginDate.Year, beginDate.Month, 1);
        var end = new DateTime(endDate.Year, endDate.Month, 1);
        
        while (current <= end)
        {
            allMonths.Add((current.Year, current.Month));
            current = current.AddMonths(1);
        }

        var existingMonths = await GetExistingMonthsFromDbAsync(vendorName, reportType, beginDate, endDate, ct);

        // Return months that don't exist
        return allMonths.Where(m => !existingMonths.Contains(m)).ToList();
    }

    // Query database for months that already have data
    private async Task<HashSet<(int Year, int Month)>> GetExistingMonthsFromDbAsync(
        string vendorName,
        string reportType,
        DateTime beginDate,
        DateTime endDate,
        CancellationToken ct)
    {
        var existingMonths = new HashSet<(int Year, int Month)>();
        var majorReportType = reportType.Split('_')[0].ToUpperInvariant();

        try
        {
            IQueryable<(int Year, int Month)> query;

            switch (majorReportType)
            {
                case "PR":
                    query = _db.PlatformReports
                        .Where(r => r.Vendor == vendorName && r.Year >= beginDate.Year && r.Year <= endDate.Year)
                        .Select(r => new { r.Year, r.Month })
                        .Distinct()
                        .Select(r => ValueTuple.Create(r.Year, r.Month));
                    break;
                case "DR":
                    query = _db.DatabaseReports
                        .Where(r => r.Vendor == vendorName && r.Year >= beginDate.Year && r.Year <= endDate.Year)
                        .Select(r => new { r.Year, r.Month })
                        .Distinct()
                        .Select(r => ValueTuple.Create(r.Year, r.Month));
                    break;
                case "TR":
                    query = _db.TitleReports
                        .Where(r => r.Vendor == vendorName && r.Year >= beginDate.Year && r.Year <= endDate.Year)
                        .Select(r => new { r.Year, r.Month })
                        .Distinct()
                        .Select(r => ValueTuple.Create(r.Year, r.Month));
                    break;
                case "IR":
                    query = _db.ItemReports
                        .Where(r => r.Vendor == vendorName && r.Year >= beginDate.Year && r.Year <= endDate.Year)
                        .Select(r => new { r.Year, r.Month })
                        .Distinct()
                        .Select(r => ValueTuple.Create(r.Year, r.Month));
                    break;
                default:
                    return existingMonths;
            }

            var results = await query.ToListAsync(ct);
            foreach (var r in results)
            {
                existingMonths.Add(r);
            }
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Failed to query existing months for {Vendor}/{ReportType}", vendorName, reportType);
        }

        return existingMonths;
    }

    // Group consecutive months into date ranges
    private List<(DateTime Begin, DateTime End)> GroupConsecutiveMonths(List<(int Year, int Month)> months)
    {
        if (months.Count == 0) return new List<(DateTime, DateTime)>();

        months = months.OrderBy(m => m.Year).ThenBy(m => m.Month).ToList();
        var ranges = new List<(DateTime Begin, DateTime End)>();

        var rangeStart = new DateTime(months[0].Year, months[0].Month, 1);
        var rangeEnd = rangeStart;

        for (int i = 1; i < months.Count; i++)
        {
            var currentMonth = new DateTime(months[i].Year, months[i].Month, 1);
            var prevMonth = new DateTime(months[i - 1].Year, months[i - 1].Month, 1).AddMonths(1);

            if (currentMonth == prevMonth)
            {
                // Consecutive
                rangeEnd = currentMonth;
            }
            else
            {
                // Gap
                ranges.Add((rangeStart, new DateTime(rangeEnd.Year, rangeEnd.Month, DateTime.DaysInMonth(rangeEnd.Year, rangeEnd.Month))));
                rangeStart = currentMonth;
                rangeEnd = currentMonth;
            }
        }

        // Add final range
        ranges.Add((rangeStart, new DateTime(rangeEnd.Year, rangeEnd.Month, DateTime.DaysInMonth(rangeEnd.Year, rangeEnd.Month))));

        return ranges;
    }

    // Fetch a single report
    public async Task<FetchResult> FetchSingleReportAsync(
        Vendor vendor,
        string reportType,
        DateTime beginDate,
        DateTime endDate,
        CancellationToken ct = default)
    {
        var result = new FetchResult
        {
            VendorName = vendor.Name,
            ReportType = reportType,
            BeginDate = beginDate,
            EndDate = endDate
        };

        try
        {
            var sushiResult = await _sushiClient.FetchReportAsync(vendor, reportType, beginDate, endDate, ct);

            if (!sushiResult.Success)
            {
                result.Error = sushiResult.Error;
                result.ErrorDetails = sushiResult.ErrorDetails;
                return result;
            }

            if (string.IsNullOrWhiteSpace(sushiResult.JsonData))
            {
                result.Error = "Empty response from vendor";
                return result;
            }

            var yearDir = GetYearDirectory(beginDate, endDate, vendor.Name);
            var fileName = GenerateFileName(vendor.Name, reportType, beginDate, endDate);
            var tsvPath = Path.Combine(yearDir, fileName + ".tsv");
            var jsonPath = Path.Combine(yearDir, fileName + ".json");

            // Save JSON (for debugging/reference)
            Directory.CreateDirectory(yearDir);
            await File.WriteAllTextAsync(jsonPath, sushiResult.JsonData, ct);
            result.JsonFilePath = jsonPath;

            // Convert to TSV and save
            var conversionResult = await _converter.ConvertAndSaveAsync(sushiResult.JsonData, tsvPath, vendor.Name);

            if (!conversionResult.Success)
            {
                result.Error = $"Conversion failed: {conversionResult.Error}";
                return result;
            }

            result.TsvFilePath = tsvPath;
            result.RecordsImported = conversionResult.RecordCount;
            result.Success = true;
            result.Message = $"Saved to {Path.GetFileName(tsvPath)} ({conversionResult.RecordCount} records)";

            Log.Information("Fetched {ReportType} from {VendorName}: {TsvFile}",
                reportType, vendor.Name, tsvPath);
        }
        catch (OperationCanceledException)
        {
            result.Error = "Cancelled";
            result.Cancelled = true;
        }
        catch (Exception ex)
        {
            result.Error = ex.Message;
            Log.Error(ex, "Failed to fetch {ReportType} from {VendorName}", reportType, vendor.Name);
        }

        return result;
    }

    // Fetch reports with custom SUSHI parameters (for Special Reports)
    public async Task<List<FetchResult>> FetchWithCustomParametersAsync(
        IEnumerable<Vendor> vendors,
        string reportType,
        DateTime beginDate,
        DateTime endDate,
        Dictionary<string, string> customParameters,
        bool excludeMonthlyDetails = false,
        IProgress<FetchProgress>? progress = null,
        CancellationToken ct = default)
    {
        var results = new System.Collections.Concurrent.ConcurrentBag<FetchResult>();
        var vendorList = vendors.Where(v => !v.IsNonSushi && !string.IsNullOrWhiteSpace(v.BaseUrl)).ToList();

        if (vendorList.Count == 0)
        {
            Log.Warning("No valid SUSHI vendors provided for special fetch");
            return new List<FetchResult>();
        }

        var totalOperations = vendorList.Count;
        var completedOperations = 0;

        Log.Information("Starting parallel special fetch: {VendorCount} vendors (concurrent: {CV})",
            vendorList.Count, ConcurrentVendors);

        // Use semaphore to limit concurrent vendors
        using var vendorSemaphore = new SemaphoreSlim(ConcurrentVendors);

        var tasks = vendorList.Select(async vendor =>
        {
            await vendorSemaphore.WaitAsync(ct);
            try
            {
                ct.ThrowIfCancellationRequested();

                // Apply per-vendor rate limiting
                await ApplyRateLimitAsync(vendor.Name, ct);

                var opNum = Interlocked.Increment(ref completedOperations);

                progress?.Report(new FetchProgress
                {
                    CurrentOperation = opNum,
                    TotalOperations = totalOperations,
                    VendorName = vendor.Name,
                    ReportType = reportType,
                    Status = "Fetching..."
                });

                var result = await FetchSingleReportWithParamsAsync(vendor, reportType, beginDate, endDate, customParameters, ct);
                results.Add(result);

                progress?.Report(new FetchProgress
                {
                    CurrentOperation = opNum,
                    TotalOperations = totalOperations,
                    VendorName = vendor.Name,
                    ReportType = reportType,
                    Status = result.Success ? $"Saved {Path.GetFileName(result.TsvFilePath)}" : $"Error: {result.Error}"
                });
            }
            finally
            {
                vendorSemaphore.Release();
            }
        });

        await Task.WhenAll(tasks);

        return results.ToList();
    }

    // Fetch a single report with custom parameters
    private async Task<FetchResult> FetchSingleReportWithParamsAsync(
        Vendor vendor,
        string reportType,
        DateTime beginDate,
        DateTime endDate,
        Dictionary<string, string> customParameters,
        CancellationToken ct)
    {
        var result = new FetchResult
        {
            VendorName = vendor.Name,
            ReportType = reportType,
            BeginDate = beginDate,
            EndDate = endDate
        };

        try
        {
            var sushiResult = await _sushiClient.FetchReportWithParamsAsync(
                vendor, reportType, beginDate, endDate, customParameters, ct);

            if (!sushiResult.Success)
            {
                result.Error = sushiResult.Error;
                result.ErrorDetails = sushiResult.ErrorDetails;
                return result;
            }

            if (string.IsNullOrWhiteSpace(sushiResult.JsonData))
            {
                result.Error = "Empty response from vendor";
                return result;
            }

            var outputDir = Path.Combine(OutputDirectory.Replace("yearly_files", "other_files"), 
                beginDate.Year.ToString(), 
                string.Join("", vendor.Name.Split(Path.GetInvalidFileNameChars())));
            Directory.CreateDirectory(outputDir);

            var monthNames = new[] { "", "Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec" };
            var cleanVendor = string.Join("", vendor.Name.Split(Path.GetInvalidFileNameChars()));
            var paramSuffix = customParameters.Count > 0 ? "_special" : "";
            var fileName = $"{cleanVendor}_{reportType}{paramSuffix}_{beginDate.Year}-{monthNames[beginDate.Month]}_{endDate.Year}-{monthNames[endDate.Month]}";

            var tsvPath = Path.Combine(outputDir, fileName + ".tsv");
            var jsonPath = Path.Combine(outputDir, fileName + ".json");

            // Save JSON
            await File.WriteAllTextAsync(jsonPath, sushiResult.JsonData, ct);
            result.JsonFilePath = jsonPath;

            // Convert to TSV
            var conversionResult = await _converter.ConvertAndSaveAsync(sushiResult.JsonData, tsvPath, vendor.Name);

            if (!conversionResult.Success)
            {
                result.Error = $"Conversion failed: {conversionResult.Error}";
                return result;
            }

            result.TsvFilePath = tsvPath;
            result.RecordsImported = conversionResult.RecordCount;
            result.Success = true;
            result.Message = $"Saved to {Path.GetFileName(tsvPath)} ({conversionResult.RecordCount} records)";

            Log.Information("Fetched special {ReportType} from {VendorName}: {TsvFile}",
                reportType, vendor.Name, tsvPath);
        }
        catch (OperationCanceledException)
        {
            result.Error = "Cancelled";
            result.Cancelled = true;
        }
        catch (Exception ex)
        {
            result.Error = ex.Message;
            Log.Error(ex, "Failed to fetch special {ReportType} from {VendorName}", reportType, vendor.Name);
        }

        return result;
    }

    private string GetYearDirectory(DateTime beginDate, DateTime endDate, string vendorName)
    {
        // If same year, use that year; otherwise use end year
        var year = beginDate.Year == endDate.Year ? beginDate.Year : endDate.Year;
        var cleanVendor = string.Join("", vendorName.Split(Path.GetInvalidFileNameChars()));
        return Path.Combine(OutputDirectory, year.ToString(), cleanVendor);
    }

    private string GenerateFileName(string vendorName, string reportType, DateTime beginDate, DateTime endDate)
    {
        var monthNames = new[] { "", "Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec" };
        var cleanVendor = string.Join("", vendorName.Split(Path.GetInvalidFileNameChars()));
        return $"{cleanVendor}_{reportType}_{beginDate.Year}-{monthNames[beginDate.Month]}_{endDate.Year}-{monthNames[endDate.Month]}";
    }

    // Consolidate multiple vendor reports into a single TSV file per report type
    public async Task<Dictionary<string, string>> ConsolidateReportsAsync(
        List<FetchResult> results,
        DateTime beginDate,
        DateTime endDate,
        string? institutionName = null,
        CancellationToken ct = default)
    {
        var consolidatedPaths = new Dictionary<string, string>();
        
        var groupedByReportType = results
            .Where(r => r.Success && !r.Skipped && !string.IsNullOrEmpty(r.TsvFilePath) && File.Exists(r.TsvFilePath))
            .GroupBy(r => r.ReportType.Split('_')[0].ToUpperInvariant());

        foreach (var group in groupedByReportType)
        {
            ct.ThrowIfCancellationRequested();

            var reportType = group.Key;
            var reportsForType = group.ToList();

            if (reportsForType.Count < 2)
            {
                continue;
            }

            try
            {
                // PHASE 1: Collect all unique headers across all TSV files
                var allHeaders = new List<string>();
                var vendorHeaders = new Dictionary<string, string[]>();
                var vendorDataRows = new Dictionary<string, List<string[]>>();

                foreach (var result in reportsForType)
                {
                    ct.ThrowIfCancellationRequested();
                    
                    using var reader = new StreamReader(result.TsvFilePath!);
                    string? line;
                    int lineNumber = 0;
                    string[]? headers = null;

                    while ((line = await reader.ReadLineAsync()) != null)
                    {
                        lineNumber++;

                        // Look for column header row
                        if (lineNumber <= 15 && !string.IsNullOrWhiteSpace(line))
                        {
                            if (line.StartsWith("Title\t") || 
                                line.StartsWith("Database\t") ||
                                line.StartsWith("Platform\t") || 
                                line.StartsWith("Item\t"))
                            {
                                headers = line.Split('\t');
                                vendorHeaders[result.VendorName] = headers;
                                
                                // Merge into allHeaders preserving order
                                foreach (var header in headers)
                                {
                                    if (!allHeaders.Contains(header, StringComparer.OrdinalIgnoreCase))
                                    {
                                        allHeaders.Add(header);
                                    }
                                }
                            }
                            continue;
                        }

                        if (string.IsNullOrWhiteSpace(line) || headers == null)
                            continue;

                        // Store data row
                        if (!vendorDataRows.ContainsKey(result.VendorName))
                            vendorDataRows[result.VendorName] = new List<string[]>();
                        
                        vendorDataRows[result.VendorName].Add(line.Split('\t'));
                    }
                }

                if (allHeaders.Count == 0)
                {
                    Log.Warning("No headers found for {ReportType} consolidation", reportType);
                    continue;
                }

                // PHASE 2: Write consolidated file with superset headers
                var consolidatedDir = Path.Combine(OutputDirectory, "Consolidated");
                Directory.CreateDirectory(consolidatedDir);

                var monthNames = new[] { "", "Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec" };
                var fileName = $"Consolidated_{reportType}_{beginDate.Year}-{monthNames[beginDate.Month]}_{endDate.Year}-{monthNames[endDate.Month]}.tsv";
                var consolidatedPath = Path.Combine(consolidatedDir, fileName);

                var utf8NoBom = new System.Text.UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
                await using var writer = new StreamWriter(consolidatedPath, false, utf8NoBom);

                // Write custom header for consolidated report
                await writer.WriteLineAsync($"Report_Name\tConsolidated {GetReportTypeName(reportType)}");
                await writer.WriteLineAsync($"Report_ID\t{reportType}");
                await writer.WriteLineAsync($"Release\t5.1");
                await writer.WriteLineAsync($"Institution_Name\t{institutionName ?? "Multiple Institutions"}");
                await writer.WriteLineAsync($"Vendors\t{string.Join("; ", reportsForType.Select(r => r.VendorName))}");
                await writer.WriteLineAsync($"Metric_Types\t");
                await writer.WriteLineAsync($"Report_Filters\t");
                await writer.WriteLineAsync($"Report_Attributes\t");
                await writer.WriteLineAsync($"Exceptions\t");
                await writer.WriteLineAsync($"Reporting_Period\tBegin_Date={beginDate:yyyy-MM-dd}; End_Date={endDate:yyyy-MM-dd}");
                await writer.WriteLineAsync($"Created\t{DateTime.UtcNow:yyyy-MM-ddTHH:mm:ssZ}");
                await writer.WriteLineAsync($"Created_By\tCOUNTER 5.1 Report Tool");
                await writer.WriteLineAsync($"Registry_Record\t");
                await writer.WriteLineAsync();

                // Write superset column headers
                await writer.WriteLineAsync(string.Join("\t", allHeaders));

                int totalItems = 0;

                // PHASE 3: Remap each vendor's data to superset columns
                foreach (var result in reportsForType)
                {
                    ct.ThrowIfCancellationRequested();

                    if (!vendorHeaders.TryGetValue(result.VendorName, out var headers) ||
                        !vendorDataRows.TryGetValue(result.VendorName, out var dataRows))
                        continue;

                    // Build column index map
                    var columnMap = new int[allHeaders.Count];
                    for (int i = 0; i < allHeaders.Count; i++)
                    {
                        columnMap[i] = Array.FindIndex(headers, h => 
                            string.Equals(h, allHeaders[i], StringComparison.OrdinalIgnoreCase));
                    }

                    // Write remapped data rows
                    foreach (var row in dataRows)
                    {
                        var remappedValues = new string[allHeaders.Count];
                        for (int i = 0; i < allHeaders.Count; i++)
                        {
                            if (columnMap[i] >= 0 && columnMap[i] < row.Length)
                                remappedValues[i] = row[columnMap[i]];
                            else
                                remappedValues[i] = "";
                        }
                        await writer.WriteLineAsync(string.Join("\t", remappedValues));
                        totalItems++;
                    }
                }

                consolidatedPaths[reportType] = consolidatedPath;

                Log.Information("Consolidated {VendorCount} {ReportType} reports into {Path} ({ItemCount} items, {ColumnCount} columns)",
                    reportsForType.Count, reportType, consolidatedPath, totalItems, allHeaders.Count);
            }
            catch (Exception ex)
            {
                Log.Error(ex, "Error consolidating {ReportType} reports", reportType);
            }
        }

        return consolidatedPaths;
    }

    private string GetReportTypeName(string reportType)
    {
        return reportType switch
        {
            "PR" => "Platform Report",
            "DR" => "Database Report",
            "TR" => "Title Report",
            "IR" => "Item Report",
            _ => $"{reportType} Report"
        };
    }

    public void Dispose()
    {
        if (!_disposed)
        {
            _sushiClient.Dispose();
            _disposed = true;
        }
    }
}

// Result of a fetch operation
public class FetchResult
{
    public bool Success { get; set; }
    public bool Cancelled { get; set; }
    public bool Skipped { get; set; }
    public bool ImportedToDatabase { get; set; }
    public string? Error { get; set; }
    public string? ErrorDetails { get; set; }
    public string? Message { get; set; }
    public string VendorName { get; set; } = string.Empty;
    public string ReportType { get; set; } = string.Empty;
    public DateTime BeginDate { get; set; }
    public DateTime EndDate { get; set; }
    public string? JsonFilePath { get; set; }
    public string? TsvFilePath { get; set; }
    public int RecordsImported { get; set; }
}

// Progress information for fetch operations
public class FetchProgress
{
    public int CurrentOperation { get; set; }
    public int TotalOperations { get; set; }
    public string VendorName { get; set; } = string.Empty;
    public string ReportType { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public double Percentage => TotalOperations > 0 ? (double)CurrentOperation / TotalOperations * 100 : 0;
}
