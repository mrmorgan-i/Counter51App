using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Counter51.Core.Interfaces;
using Counter51.Core.Models;
using Counter51.Infrastructure.Data;
using Counter51.Infrastructure.Sushi;
using Microsoft.Extensions.DependencyInjection;
using Serilog;

namespace Counter51.App.ViewModels;

/// <summary>
/// ViewModel for SUSHI Fetch page
/// </summary>
public partial class FetchViewModel : ObservableObject
{
    private readonly IVendorRepository _vendorRepo;
    private readonly ISettingsService _settingsService;
    private AppSettings _settings = new();
    private CancellationTokenSource? _cts;

    public static readonly string[] MasterReports = { "PR", "DR", "TR", "IR" };
    public static readonly string[] PlatformViews = { "PR", "PR_P1" };
    public static readonly string[] DatabaseViews = { "DR", "DR_D1", "DR_D2" };
    public static readonly string[] TitleViews = { "TR", "TR_B1", "TR_B2", "TR_B3", "TR_J1", "TR_J2", "TR_J3", "TR_J4" };
    public static readonly string[] ItemViews = { "IR", "IR_A1", "IR_M1" };

    [ObservableProperty]
    private bool _isLoading;

    [ObservableProperty]
    private string _status = "Select vendors and date range to fetch reports";

    [ObservableProperty]
    private ObservableCollection<VendorCheckItem> _vendors = new();

    [ObservableProperty]
    private DateTimeOffset _beginDate = new DateTimeOffset(new DateTime(DateTime.Now.Year, 1, 1));

    [ObservableProperty]
    private DateTimeOffset _endDate = new DateTimeOffset(new DateTime(DateTime.Now.Year, Math.Max(DateTime.Now.Month - 1, 1), 1));

    [ObservableProperty]
    private ObservableCollection<ReportTypeCheckItem> _reportTypes = new();

    [ObservableProperty]
    private double _progress;

    [ObservableProperty]
    private ObservableCollection<FetchResultItem> _results = new();

    [ObservableProperty]
    private string _outputDirectory = string.Empty;

    [ObservableProperty]
    private int _successCount;

    [ObservableProperty]
    private int _failCount;

    [ObservableProperty]
    private int _fetchAllYear = DateTime.Now.Year;

    [ObservableProperty]
    private bool _consolidateReports;

    [ObservableProperty]
    private bool _skipExistingMonths = true;

    [ObservableProperty]
    private bool _importToDatabase = true;

    public FetchViewModel(IVendorRepository vendorRepo, ISettingsService settingsService)
    {
        _vendorRepo = vendorRepo;
        _settingsService = settingsService;
        InitializeReportTypes();
    }

    private void InitializeReportTypes()
    {
        ReportTypes = new ObservableCollection<ReportTypeCheckItem>
        {
            new() { ReportId = "PR", Description = "Platform Master Report", IsSelected = true },
            new() { ReportId = "DR", Description = "Database Master Report", IsSelected = true },
            new() { ReportId = "TR", Description = "Title Master Report", IsSelected = true },
            new() { ReportId = "IR", Description = "Item Master Report", IsSelected = false },
            
            new() { ReportId = "PR_P1", Description = "Platform Usage", Category = "Platform Views" },
            
            new() { ReportId = "DR_D1", Description = "Database Search & Item Usage", Category = "Database Views" },
            new() { ReportId = "DR_D2", Description = "Database Access Denied", Category = "Database Views" },
            
            new() { ReportId = "TR_B1", Description = "Book Requests (Controlled)", Category = "Title Views" },
            new() { ReportId = "TR_B2", Description = "Book Access Denied", Category = "Title Views" },
            new() { ReportId = "TR_B3", Description = "Book Usage by Access Type", Category = "Title Views" },
            new() { ReportId = "TR_J1", Description = "Journal Requests (Controlled)", Category = "Title Views" },
            new() { ReportId = "TR_J2", Description = "Journal Access Denied", Category = "Title Views" },
            new() { ReportId = "TR_J3", Description = "Journal Usage by Access Type", Category = "Title Views" },
            new() { ReportId = "TR_J4", Description = "Journal Requests by YOP", Category = "Title Views" },
            
            new() { ReportId = "IR_A1", Description = "Journal Article Requests", Category = "Item Views" },
            new() { ReportId = "IR_M1", Description = "Multimedia Item Requests", Category = "Item Views" }
        };
    }

    [RelayCommand]
    private async Task LoadAsync()
    {
        try
        {
            // Load user settings
            _settings = await _settingsService.LoadAsync();
            
            // Apply settings to view model
            OutputDirectory = ResolveOutputDirectory(_settings.YearlyDirectory);
            
            var vendors = await _vendorRepo.GetAllAsync();
            Vendors = new ObservableCollection<VendorCheckItem>(
                vendors
                    .Where(v => !v.IsNonSushi && !string.IsNullOrWhiteSpace(v.BaseUrl))
                    .Select(v => new VendorCheckItem { Vendor = v, IsSelected = true }));

            Status = Vendors.Count > 0 
                ? $"Found {Vendors.Count} SUSHI-enabled vendor(s). Select date range and click Fetch."
                : "No SUSHI vendors configured. Add vendors with SUSHI URLs first.";
                
            Log.Information("Loaded settings: OutputDir={Dir}, Timeout={Timeout}s, Interval={Interval}s", 
                OutputDirectory, _settings.RequestTimeout, _settings.RequestInterval);
        }
        catch (Exception ex)
        {
            Status = $"Error loading vendors: {ex.Message}";
            Log.Error(ex, "Failed to load vendors for fetch");
        }
    }
    
    // Resolve relative paths to absolute paths (relative to Documents/Counter51)
    private static string ResolveOutputDirectory(string path)
    {
        if (Path.IsPathRooted(path))
            return path;
            
        var baseDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            "Counter51");
        return Path.Combine(baseDir, path.TrimStart('.', '/', '\\'));
    }

    [RelayCommand]
    private void SelectAllVendors()
    {
        foreach (var v in Vendors) v.IsSelected = true;
    }

    [RelayCommand]
    private void SelectNoVendors()
    {
        foreach (var v in Vendors) v.IsSelected = false;
    }

    [RelayCommand]
    private void SelectMasterReports()
    {
        foreach (var rt in ReportTypes)
        {
            rt.IsSelected = MasterReports.Contains(rt.ReportId);
        }
    }

    [RelayCommand]
    private void SelectNoReports()
    {
        foreach (var rt in ReportTypes) rt.IsSelected = false;
    }

    // Fetch All Reports for a Calendar Year
    [RelayCommand]
    private async Task FetchAllForYearAsync()
    {
        var selectedVendors = Vendors.Where(v => v.IsSelected).Select(v => v.Vendor).ToList();

        if (selectedVendors.Count == 0)
        {
            Status = "No vendors selected";
            return;
        }

        var currentDate = DateTime.Now;
        DateTime beginDateTime, endDateTime;

        if (FetchAllYear == currentDate.Year)
        {
            beginDateTime = new DateTime(FetchAllYear, 1, 1);
            endDateTime = new DateTime(FetchAllYear, Math.Max(currentDate.Month - 1, 1), 1);
        }
        else if (FetchAllYear < currentDate.Year)
        {
            beginDateTime = new DateTime(FetchAllYear, 1, 1);
            endDateTime = new DateTime(FetchAllYear, 12, 31);
        }
        else
        {
            Status = "Cannot fetch future year data";
            return;
        }

        await FetchReportsInternalAsync(selectedVendors, MasterReports.ToList(), beginDateTime, endDateTime);
    }

    [RelayCommand]
    private async Task FetchAsync()
    {
        var selectedVendors = Vendors.Where(v => v.IsSelected).Select(v => v.Vendor).ToList();

        if (selectedVendors.Count == 0)
        {
            Status = "No vendors selected";
            return;
        }

        var reportTypes = ReportTypes.Where(r => r.IsSelected).Select(r => r.ReportId).ToList();

        if (reportTypes.Count == 0)
        {
            Status = "No report types selected";
            return;
        }

        if (EndDate < BeginDate)
        {
            Status = "End date must be after begin date";
            return;
        }

        var beginDateTime = new DateTime(BeginDate.Year, BeginDate.Month, 1);
        var endDateTime = new DateTime(EndDate.Year, EndDate.Month, DateTime.DaysInMonth(EndDate.Year, EndDate.Month));

        await FetchReportsInternalAsync(selectedVendors, reportTypes, beginDateTime, endDateTime);
    }

    private async Task FetchReportsInternalAsync(
        List<Vendor> vendors,
        List<string> reportTypes,
        DateTime beginDateTime,
        DateTime endDateTime)
    {
        IsLoading = true;
        Results.Clear();
        Progress = 0;
        SuccessCount = 0;
        FailCount = 0;
        _cts = new CancellationTokenSource();

        try
        {
            using var scope = App.Current.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<Counter51DbContext>();

            // Create FetchService with user settings
            using var fetchService = new FetchService(
                db, 
                _settings.RequestTimeout, 
                _settings.UserAgent)
            {
                OutputDirectory = OutputDirectory,
                RequestIntervalMs = _settings.RequestInterval * 1000,
                ConcurrentVendors = _settings.ConcurrentVendors,
                ConcurrentReports = _settings.ConcurrentReports
            };

            var progressHandler = new Progress<FetchProgress>(p =>
            {
                Progress = p.Percentage;
                Status = $"Fetching {p.ReportType} from {p.VendorName} ({p.CurrentOperation}/{p.TotalOperations})";
            });

            var fetchResults = await fetchService.FetchAsync(
                vendors,
                reportTypes,
                beginDateTime,
                endDateTime,
                SkipExistingMonths,
                ImportToDatabase,
                progressHandler,
                _cts.Token);

            var skippedCount = 0;
            foreach (var result in fetchResults)
            {
                Results.Add(new FetchResultItem
                {
                    VendorName = result.VendorName,
                    ReportType = result.ReportType,
                    Success = result.Success,
                    Skipped = result.Skipped,
                    Message = result.Skipped ? "Skipped (data exists)" : (result.Success ? result.Message : result.Error),
                    FilePath = result.TsvFilePath
                });

                if (result.Skipped) skippedCount++;
                else if (result.Success) SuccessCount++;
                else FailCount++;
            }

            if (ConsolidateReports && vendors.Count >= 2)
            {
                Status = "Consolidating reports...";
                var consolidatedPaths = await fetchService.ConsolidateReportsAsync(
                    fetchResults, beginDateTime, endDateTime, null, _cts.Token);
                
                if (consolidatedPaths.Count > 0)
                {
                    foreach (var (reportType, path) in consolidatedPaths)
                    {
                        Results.Add(new FetchResultItem
                        {
                            VendorName = "All Vendors",
                            ReportType = $"{reportType} (Consolidated)",
                            Success = true,
                            Message = $"Saved to {Path.GetFileName(path)}",
                            FilePath = path
                        });
                    }
                    Log.Information("Consolidated {Count} report types", consolidatedPaths.Count);
                }
            }

            var skippedMsg = skippedCount > 0 ? $", {skippedCount} skipped" : "";
            Status = $"Completed: {SuccessCount} succeeded, {FailCount} failed{skippedMsg}. Files saved to: {OutputDirectory}";
            Progress = 100;

            Log.Information("Fetch complete: {Success}/{Total} reports",
                SuccessCount, fetchResults.Count);
        }
        catch (OperationCanceledException)
        {
            Status = "Fetch cancelled";
        }
        catch (Exception ex)
        {
            Status = $"Fetch error: {ex.Message}";
            Log.Error(ex, "Fetch failed");
        }
        finally
        {
            IsLoading = false;
            _cts?.Dispose();
            _cts = null;
        }
    }

    [RelayCommand]
    private void Cancel()
    {
        _cts?.Cancel();
        Status = "Cancelling...";
    }

    [RelayCommand]
    private void OpenOutputFolder()
    {
        try
        {
            if (Directory.Exists(OutputDirectory))
            {
                System.Diagnostics.Process.Start("explorer.exe", OutputDirectory);
            }
            else
            {
                Directory.CreateDirectory(OutputDirectory);
                System.Diagnostics.Process.Start("explorer.exe", OutputDirectory);
            }
        }
        catch (Exception ex)
        {
            Status = $"Could not open folder: {ex.Message}";
        }
    }

}

// Vendor with selection checkbox
public partial class VendorCheckItem : ObservableObject
{
    public Vendor Vendor { get; set; } = null!;

    [ObservableProperty]
    private bool _isSelected;
}

// Report type with selection checkbox
public partial class ReportTypeCheckItem : ObservableObject
{
    public string ReportId { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string? Category { get; set; }

    [ObservableProperty]
    private bool _isSelected;

    public string DisplayText => $"{ReportId} - {Description}";
}

// Display item for fetch results
public class FetchResultItem
{
    public string VendorName { get; set; } = string.Empty;
    public string ReportType { get; set; } = string.Empty;
    public bool Success { get; set; }
    public bool Skipped { get; set; }
    public string? Message { get; set; }
    public string? FilePath { get; set; }

    public string StatusText => Message ?? "";
    public string StatusIcon => Skipped ? "⏭" : (Success ? "✓" : "✗");
}
