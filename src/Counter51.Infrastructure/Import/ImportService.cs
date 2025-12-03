using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Counter51.Core.Interfaces;
using Counter51.Core.Models.Reports.StandardViews;
using Counter51.Infrastructure.Data;
using Counter51.Infrastructure.Parsing;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace Counter51.Infrastructure.Import;

/// <summary>
/// Service for importing COUNTER 5.1 reports
/// </summary>
public class ImportService
{
    private readonly Counter51DbContext _db;
    private readonly TsvReportParser _parser;

    public ImportService(Counter51DbContext db)
    {
        _db = db;
        _parser = new TsvReportParser();
    }

    // Import a TSV report file
    public async Task<ImportResult> ImportTsvAsync(
        string filePath,
        string vendorName,
        CancellationToken ct = default)
    {
        var result = new ImportResult
        {
            FileName = Path.GetFileName(filePath)
        };

        try
        {
            // Parse the file
            var parseResult = await _parser.ParseAsync(filePath, vendorName);

            if (!parseResult.Success)
            {
                result.Error = parseResult.Error;
                return result;
            }

            result.ReportType = parseResult.ReportType;

            await using var transaction = await _db.Database.BeginTransactionAsync(ct);
            
            try
            {
                // Delete existing records for the same vendor/months to prevent duplicates
                var monthsCovered = GetMonthsCoveredByRecords(parseResult);
                if (monthsCovered.Any())
                {
                    await DeleteExistingRecordsForMonthsAsync(vendorName, parseResult.ReportType, monthsCovered, ct);
                }

                // Insert new records based on report type
                switch (parseResult.ReportType.ToUpperInvariant())
                {
                    case "PR":
                        await _db.PlatformReports.AddRangeAsync(parseResult.PlatformReports, ct);
                        result.RecordsImported = parseResult.PlatformReports.Count;
                        break;

                    case "DR":
                        await _db.DatabaseReports.AddRangeAsync(parseResult.DatabaseReports, ct);
                        result.RecordsImported = parseResult.DatabaseReports.Count;
                        break;

                    case "TR":
                        await _db.TitleReports.AddRangeAsync(parseResult.TitleReports, ct);
                        result.RecordsImported = parseResult.TitleReports.Count;
                        break;

                    case "IR":
                        await _db.ItemReports.AddRangeAsync(parseResult.ItemReports, ct);
                        result.RecordsImported = parseResult.ItemReports.Count;
                        break;

                    case "PR_P1":
                        await _db.PlatformUsageReports.AddRangeAsync(parseResult.PlatformUsageReports, ct);
                        result.RecordsImported = parseResult.PlatformUsageReports.Count;
                        break;

                    case "DR_D1":
                        await _db.DatabaseSearchUsageReports.AddRangeAsync(parseResult.DatabaseSearchUsageReports, ct);
                        result.RecordsImported = parseResult.DatabaseSearchUsageReports.Count;
                        break;

                    case "DR_D2":
                        await _db.DatabaseAccessDeniedReports.AddRangeAsync(parseResult.DatabaseAccessDeniedReports, ct);
                        result.RecordsImported = parseResult.DatabaseAccessDeniedReports.Count;
                        break;

                    case "TR_B1":
                        await _db.BookRequestsReports.AddRangeAsync(parseResult.BookRequestsReports, ct);
                        result.RecordsImported = parseResult.BookRequestsReports.Count;
                        break;

                    case "TR_B2":
                        await _db.BookAccessDeniedReports.AddRangeAsync(parseResult.BookAccessDeniedReports, ct);
                        result.RecordsImported = parseResult.BookAccessDeniedReports.Count;
                        break;

                    case "TR_B3":
                        await _db.BookUsageByAccessTypeReports.AddRangeAsync(parseResult.BookUsageByAccessTypeReports, ct);
                        result.RecordsImported = parseResult.BookUsageByAccessTypeReports.Count;
                        break;

                    case "TR_J1":
                        await _db.JournalRequestsReports.AddRangeAsync(parseResult.JournalRequestsReports, ct);
                        result.RecordsImported = parseResult.JournalRequestsReports.Count;
                        break;

                    case "TR_J2":
                        await _db.JournalAccessDeniedReports.AddRangeAsync(parseResult.JournalAccessDeniedReports, ct);
                        result.RecordsImported = parseResult.JournalAccessDeniedReports.Count;
                        break;

                    case "TR_J3":
                        await _db.JournalUsageByAccessTypeReports.AddRangeAsync(parseResult.JournalUsageByAccessTypeReports, ct);
                        result.RecordsImported = parseResult.JournalUsageByAccessTypeReports.Count;
                        break;

                    case "TR_J4":
                        await _db.JournalRequestsByYopReports.AddRangeAsync(parseResult.JournalRequestsByYopReports, ct);
                        result.RecordsImported = parseResult.JournalRequestsByYopReports.Count;
                        break;

                    case "IR_A1":
                        await _db.ArticleRequestsReports.AddRangeAsync(parseResult.ArticleRequestsReports, ct);
                        result.RecordsImported = parseResult.ArticleRequestsReports.Count;
                        break;

                    case "IR_M1":
                        await _db.MultimediaRequestsReports.AddRangeAsync(parseResult.MultimediaRequestsReports, ct);
                        result.RecordsImported = parseResult.MultimediaRequestsReports.Count;
                        break;
                }

                await _db.SaveChangesAsync(ct);
                await transaction.CommitAsync(ct);
                
                result.Success = true;

                Log.Information("Imported {Count} {ReportType} records from {File}",
                    result.RecordsImported, result.ReportType, result.FileName);
            }
            catch (Exception ex)
            {
                result.Error = ex.Message;
                Log.Error(ex, "Failed to import {File} - transaction rolled back", filePath);
            }
        }
        catch (Exception ex)
        {
            result.Error = ex.Message;
            Log.Error(ex, "Failed to parse {File}", filePath);
        }

        return result;
    }

    // Import multiple TSV files
    public async Task<List<ImportResult>> ImportMultipleAsync(
        IEnumerable<string> filePaths,
        string vendorName,
        IProgress<ImportProgress>? progress = null,
        CancellationToken ct = default)
    {
        var results = new List<ImportResult>();
        var files = new List<string>(filePaths);
        var totalFiles = files.Count;
        var currentFile = 0;

        foreach (var filePath in files)
        {
            ct.ThrowIfCancellationRequested();

            currentFile++;
            progress?.Report(new ImportProgress
            {
                CurrentFile = currentFile,
                TotalFiles = totalFiles,
                FileName = Path.GetFileName(filePath),
                Status = "Importing..."
            });

            var result = await ImportTsvAsync(filePath, vendorName, ct);
            results.Add(result);

            progress?.Report(new ImportProgress
            {
                CurrentFile = currentFile,
                TotalFiles = totalFiles,
                FileName = Path.GetFileName(filePath),
                Status = result.Success ? "Complete" : $"Error: {result.Error}"
            });
        }

        return results;
    }

    // Get the unique year/month combinations from parsed records
    private HashSet<(int Year, int Month)> GetMonthsCoveredByRecords(ParseResult parseResult)
    {
        var months = new HashSet<(int Year, int Month)>();

        // Check all report types for months
        foreach (var r in parseResult.PlatformReports) months.Add((r.Year, r.Month));
        foreach (var r in parseResult.DatabaseReports) months.Add((r.Year, r.Month));
        foreach (var r in parseResult.TitleReports) months.Add((r.Year, r.Month));
        foreach (var r in parseResult.ItemReports) months.Add((r.Year, r.Month));
        foreach (var r in parseResult.PlatformUsageReports) months.Add((r.Year, r.Month));
        foreach (var r in parseResult.DatabaseSearchUsageReports) months.Add((r.Year, r.Month));
        foreach (var r in parseResult.DatabaseAccessDeniedReports) months.Add((r.Year, r.Month));
        foreach (var r in parseResult.BookRequestsReports) months.Add((r.Year, r.Month));
        foreach (var r in parseResult.BookAccessDeniedReports) months.Add((r.Year, r.Month));
        foreach (var r in parseResult.BookUsageByAccessTypeReports) months.Add((r.Year, r.Month));
        foreach (var r in parseResult.JournalRequestsReports) months.Add((r.Year, r.Month));
        foreach (var r in parseResult.JournalAccessDeniedReports) months.Add((r.Year, r.Month));
        foreach (var r in parseResult.JournalUsageByAccessTypeReports) months.Add((r.Year, r.Month));
        foreach (var r in parseResult.JournalRequestsByYopReports) months.Add((r.Year, r.Month));
        foreach (var r in parseResult.ArticleRequestsReports) months.Add((r.Year, r.Month));
        foreach (var r in parseResult.MultimediaRequestsReports) months.Add((r.Year, r.Month));

        return months;
    }

    // Delete existing records for a vendor/report type for specific months
    private async Task DeleteExistingRecordsForMonthsAsync(
        string vendorName, 
        string reportType, 
        HashSet<(int Year, int Month)> months, 
        CancellationToken ct)
    {
        if (months.Count == 0) return;

        int deletedCount = 0;

        var monthKeys = months.Select(m => m.Year * 100 + m.Month).ToList();

        switch (reportType.ToUpperInvariant())
        {
            // Master Reports
            case "PR":
                deletedCount = await _db.PlatformReports
                    .Where(r => r.Vendor == vendorName && monthKeys.Contains(r.Year * 100 + r.Month))
                    .ExecuteDeleteAsync(ct);
                break;
            case "DR":
                deletedCount = await _db.DatabaseReports
                    .Where(r => r.Vendor == vendorName && monthKeys.Contains(r.Year * 100 + r.Month))
                    .ExecuteDeleteAsync(ct);
                break;
            case "TR":
                deletedCount = await _db.TitleReports
                    .Where(r => r.Vendor == vendorName && monthKeys.Contains(r.Year * 100 + r.Month))
                    .ExecuteDeleteAsync(ct);
                break;
            case "IR":
                deletedCount = await _db.ItemReports
                    .Where(r => r.Vendor == vendorName && monthKeys.Contains(r.Year * 100 + r.Month))
                    .ExecuteDeleteAsync(ct);
                break;

            // Platform Standard Views
            case "PR_P1":
                deletedCount = await _db.PlatformUsageReports
                    .Where(r => r.Vendor == vendorName && monthKeys.Contains(r.Year * 100 + r.Month))
                    .ExecuteDeleteAsync(ct);
                break;

            // Database Standard Views
            case "DR_D1":
                deletedCount = await _db.DatabaseSearchUsageReports
                    .Where(r => r.Vendor == vendorName && monthKeys.Contains(r.Year * 100 + r.Month))
                    .ExecuteDeleteAsync(ct);
                break;
            case "DR_D2":
                deletedCount = await _db.DatabaseAccessDeniedReports
                    .Where(r => r.Vendor == vendorName && monthKeys.Contains(r.Year * 100 + r.Month))
                    .ExecuteDeleteAsync(ct);
                break;

            // Book Standard Views
            case "TR_B1":
                deletedCount = await _db.BookRequestsReports
                    .Where(r => r.Vendor == vendorName && monthKeys.Contains(r.Year * 100 + r.Month))
                    .ExecuteDeleteAsync(ct);
                break;
            case "TR_B2":
                deletedCount = await _db.BookAccessDeniedReports
                    .Where(r => r.Vendor == vendorName && monthKeys.Contains(r.Year * 100 + r.Month))
                    .ExecuteDeleteAsync(ct);
                break;
            case "TR_B3":
                deletedCount = await _db.BookUsageByAccessTypeReports
                    .Where(r => r.Vendor == vendorName && monthKeys.Contains(r.Year * 100 + r.Month))
                    .ExecuteDeleteAsync(ct);
                break;

            // Journal Standard Views
            case "TR_J1":
                deletedCount = await _db.JournalRequestsReports
                    .Where(r => r.Vendor == vendorName && monthKeys.Contains(r.Year * 100 + r.Month))
                    .ExecuteDeleteAsync(ct);
                break;
            case "TR_J2":
                deletedCount = await _db.JournalAccessDeniedReports
                    .Where(r => r.Vendor == vendorName && monthKeys.Contains(r.Year * 100 + r.Month))
                    .ExecuteDeleteAsync(ct);
                break;
            case "TR_J3":
                deletedCount = await _db.JournalUsageByAccessTypeReports
                    .Where(r => r.Vendor == vendorName && monthKeys.Contains(r.Year * 100 + r.Month))
                    .ExecuteDeleteAsync(ct);
                break;
            case "TR_J4":
                deletedCount = await _db.JournalRequestsByYopReports
                    .Where(r => r.Vendor == vendorName && monthKeys.Contains(r.Year * 100 + r.Month))
                    .ExecuteDeleteAsync(ct);
                break;

            // Item Standard Views
            case "IR_A1":
                deletedCount = await _db.ArticleRequestsReports
                    .Where(r => r.Vendor == vendorName && monthKeys.Contains(r.Year * 100 + r.Month))
                    .ExecuteDeleteAsync(ct);
                break;
            case "IR_M1":
                deletedCount = await _db.MultimediaRequestsReports
                    .Where(r => r.Vendor == vendorName && monthKeys.Contains(r.Year * 100 + r.Month))
                    .ExecuteDeleteAsync(ct);
                break;
        }

        if (deletedCount > 0)
            Log.Information("Deleted {Count} existing {ReportType} records for vendor {Vendor} covering {MonthCount} month(s)", 
                deletedCount, reportType, vendorName, months.Count);
    }
}

// Result of importing a single file
public class ImportResult
{
    public bool Success { get; set; }
    public string? Error { get; set; }
    public string FileName { get; set; } = string.Empty;
    public string ReportType { get; set; } = string.Empty;
    public int RecordsImported { get; set; }
}

// Progress information for import operations
public class ImportProgress
{
    public int CurrentFile { get; set; }
    public int TotalFiles { get; set; }
    public string FileName { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public double Percentage => TotalFiles > 0 ? (double)CurrentFile / TotalFiles * 100 : 0;
}

