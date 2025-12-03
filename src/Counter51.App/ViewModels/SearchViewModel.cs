using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Counter51.Core.Constants;
using Counter51.Core.Interfaces;
using Serilog;
using Windows.Storage.Pickers;

namespace Counter51.App.ViewModels;

/// <summary>
/// ViewModel for Search page
/// </summary>
public partial class SearchViewModel : ObservableObject
{
    private readonly IReportQueryService _queryService;
    private readonly IVendorRepository _vendorRepo;
    private CancellationTokenSource? _cts;

    [ObservableProperty]
    private bool _isLoading;

    [ObservableProperty]
    private string _status = "Configure filters and click Search";

    public ObservableCollection<ReportTypeInfo> ReportTypes { get; } = new(CounterConstants.AllReportTypes);

    [ObservableProperty]
    private ReportTypeInfo _selectedReportType = CounterConstants.AllReportTypes[0];

    [ObservableProperty]
    private int _startYear = DateTime.Now.Year;

    [ObservableProperty]
    private int _endYear = DateTime.Now.Year;

    [ObservableProperty]
    private int _startMonth = 1;

    [ObservableProperty]
    private int _endMonth = 12;

    [ObservableProperty]
    private ObservableCollection<string> _vendors = new();

    [ObservableProperty]
    private string _selectedVendor = "(All Vendors)";

    [ObservableProperty]
    private string _nameFilter = string.Empty;

    [ObservableProperty]
    private ObservableCollection<string> _metricTypes = new() { "(All Metrics)" };

    [ObservableProperty]
    private string _selectedMetricType = "(All Metrics)";

    [ObservableProperty]
    private ObservableCollection<string> _dataTypes = new() { "(All Types)" };

    [ObservableProperty]
    private string _selectedDataType = "(All Types)";

    [ObservableProperty]
    private double _minUsage = 0;

    [ObservableProperty]
    private ObservableCollection<SearchResultItem> _results = new();

    [ObservableProperty]
    private int _totalResults;

    [ObservableProperty]
    private long _totalUsage;

    public SearchViewModel(IReportQueryService queryService, IVendorRepository vendorRepo)
    {
        _queryService = queryService;
        _vendorRepo = vendorRepo;
    }

    [RelayCommand]
    private async Task LoadAsync()
    {
        try
        {
            var vendorList = await _vendorRepo.GetAllAsync();
            var vendorNames = vendorList.Select(v => v.Name).OrderBy(n => n).ToList();
            vendorNames.Insert(0, "(All Vendors)");
            Vendors = new ObservableCollection<string>(vendorNames);
            SelectedVendor = "(All Vendors)";

            await LoadMetricTypesAsync();
            await LoadDataTypesAsync();

            Status = "Ready to search. Configure filters and click Search.";
        }
        catch (Exception ex)
        {
            Status = $"Error loading: {ex.Message}";
            Log.Error(ex, "Failed to initialize search");
        }
    }

    partial void OnSelectedReportTypeChanged(ReportTypeInfo value)
    {
        _ = LoadMetricTypesAsync();
        _ = LoadDataTypesAsync();
    }

    private async Task LoadMetricTypesAsync()
    {
        try
        {
            var metrics = new List<string> { "(All Metrics)" };
            var reportMetrics = await _queryService.GetMetricTypesAsync(SelectedReportType.Id);
            metrics.AddRange(reportMetrics);
            MetricTypes = new ObservableCollection<string>(metrics);
            SelectedMetricType = "(All Metrics)";
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Failed to load metric types");
        }
    }

    private async Task LoadDataTypesAsync()
    {
        try
        {
            var types = new List<string> { "(All Types)" };
            var reportTypes = await _queryService.GetDataTypesAsync(SelectedReportType.Id);
            types.AddRange(reportTypes);
            DataTypes = new ObservableCollection<string>(types);
            SelectedDataType = "(All Types)";
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Failed to load data types");
        }
    }

    [RelayCommand]
    private async Task SearchAsync()
    {
        IsLoading = true;
        Results.Clear();
        TotalResults = 0;
        TotalUsage = 0;
        _cts = new CancellationTokenSource();

        try
        {
            var vendorFilter = SelectedVendor == "(All Vendors)" ? null : SelectedVendor;
            var metricFilter = SelectedMetricType == "(All Metrics)" ? null : SelectedMetricType;

            Status = $"Searching {SelectedReportType.Id} reports...";

            var records = await _queryService.GetUsageAsync(
                SelectedReportType.Id,
                vendorFilter,
                null,
                StartMonth,
                EndMonth,
                metricFilter,
                _cts.Token);

            records = records.Where(r => r.Year >= StartYear && r.Year <= EndYear).ToList();

            var results = records
                .GroupBy(r => new { r.Vendor, r.Name, r.DataType, r.MetricType })
                .Select(g => new SearchResultItem
                {
                    ReportType = SelectedReportType.Id,
                    Vendor = g.Key.Vendor,
                    Name = g.Key.Name,
                    DataType = g.Key.DataType,
                    MetricType = g.Key.MetricType,
                    TotalUsage = g.Sum(r => r.Count),
                    MonthCount = g.Count()
                })
                .ToList();

            if (!string.IsNullOrWhiteSpace(NameFilter))
            {
                results = results.Where(r =>
                    r.Name.Contains(NameFilter, StringComparison.OrdinalIgnoreCase)).ToList();
            }

            if (SelectedDataType != "(All Types)")
            {
                results = results.Where(r =>
                    r.DataType?.Equals(SelectedDataType, StringComparison.OrdinalIgnoreCase) == true).ToList();
            }

            if (MinUsage > 0)
            {
                results = results.Where(r => r.TotalUsage >= (long)MinUsage).ToList();
            }

            results = results.OrderByDescending(r => r.TotalUsage).ToList();

            Results = new ObservableCollection<SearchResultItem>(results);
            TotalResults = results.Count;
            TotalUsage = results.Sum(r => r.TotalUsage);

            Status = $"Found {TotalResults:N0} results ({TotalUsage:N0} total usage)";
            Log.Information("Search completed: {Count} results for {ReportType}", TotalResults, SelectedReportType.Id);
        }
        catch (OperationCanceledException)
        {
            Status = "Search cancelled";
        }
        catch (Exception ex)
        {
            Status = $"Search error: {ex.Message}";
            Log.Error(ex, "Search failed");
        }
        finally
        {
            IsLoading = false;
            _cts?.Dispose();
            _cts = null;
        }
    }

    [RelayCommand]
    private void Clear()
    {
        Results.Clear();
        TotalResults = 0;
        TotalUsage = 0;
        NameFilter = string.Empty;
        SelectedVendor = "(All Vendors)";
        SelectedMetricType = "(All Metrics)";
        SelectedDataType = "(All Types)";
        MinUsage = 0;
        StartMonth = 1;
        EndMonth = 12;
        Status = "Filters cleared. Ready to search.";
    }

    [RelayCommand]
    private void Cancel()
    {
        _cts?.Cancel();
        Status = "Cancelling...";
    }

    [RelayCommand]
    private async Task ExportResultsAsync()
    {
        if (!Results.Any())
        {
            Status = "No results to export";
            return;
        }

        try
        {
            var picker = new FileSavePicker();
            picker.SuggestedStartLocation = PickerLocationId.DocumentsLibrary;
            picker.FileTypeChoices.Add("TSV File", new[] { ".tsv" });
            picker.SuggestedFileName = $"Search_Results_{SelectedReportType.Id}_{DateTime.Now:yyyy-MM-dd}";

            var window = App.Current.MainWindow;
            if (window is null) return;

            var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(window);
            WinRT.Interop.InitializeWithWindow.Initialize(picker, hwnd);

            var file = await picker.PickSaveFileAsync();
            if (file is null) return;

            var lines = new List<string>
            {
                string.Join("\t", "Report_Type", "Vendor", "Name", "Data_Type", "Metric_Type", "Total_Usage", "Months")
            };

            foreach (var result in Results)
            {
                lines.Add(string.Join("\t",
                    result.ReportType,
                    result.Vendor,
                    result.Name,
                    result.DataType ?? "",
                    result.MetricType ?? "",
                    result.TotalUsage,
                    result.MonthCount));
            }

            // Write without BOM for Excel compatibility
            var utf8NoBom = new System.Text.UTF8Encoding(false);
            await File.WriteAllLinesAsync(file.Path, lines, utf8NoBom);

            Status = $"Exported {Results.Count} results to {file.Name}";
            Log.Information("Exported search results to {Path}", file.Path);
        }
        catch (Exception ex)
        {
            Status = $"Export error: {ex.Message}";
            Log.Error(ex, "Failed to export search results");
        }
    }
}

// Display item for search results
public class SearchResultItem
{
    public string ReportType { get; set; } = string.Empty;
    public string Vendor { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? DataType { get; set; }
    public string? MetricType { get; set; }
    public long TotalUsage { get; set; }
    public int MonthCount { get; set; }
}
