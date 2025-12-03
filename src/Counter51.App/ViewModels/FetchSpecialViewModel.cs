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
/// ViewModel for Fetch Special Reports page
/// </summary>
public partial class FetchSpecialViewModel : ObservableObject
{
    private readonly IVendorRepository _vendorRepo;
    private readonly ISettingsService _settingsService;
    private AppSettings _settings = new();
    private CancellationTokenSource? _cts;

    #region Report Type Options
    
    // Available filter options for each report type
    public static readonly Dictionary<string, List<SpecialOption>> ReportTypeOptions = new()
    {
        ["PR"] = new List<SpecialOption>
        {
            new("Data_Type", OptionType.Filter, new[] { "Article", "Book", "Book_Segment", "Database", "Dataset", "Journal", "Multimedia", "Newspaper_or_Newsletter", "Other", "Platform", "Report", "Repository_Item", "Thesis_or_Dissertation" }),
            new("Access_Method", OptionType.Filter, new[] { "Regular", "TDM" }),
            new("Metric_Type", OptionType.Filter, new[] { "Searches_Platform", "Total_Item_Investigations", "Total_Item_Requests", "Unique_Item_Investigations", "Unique_Item_Requests", "Unique_Title_Investigations", "Unique_Title_Requests" }),
            new("Exclude_Monthly_Details", OptionType.Toggle, Array.Empty<string>())
        },
        ["DR"] = new List<SpecialOption>
        {
            new("Data_Type", OptionType.Filter, new[] { "Book", "Database", "Journal", "Multimedia", "Newspaper_or_Newsletter", "Other", "Report", "Repository_Item", "Thesis_or_Dissertation" }),
            new("Access_Method", OptionType.Filter, new[] { "Regular", "TDM" }),
            new("Metric_Type", OptionType.Filter, new[] { "Searches_Automated", "Searches_Federated", "Searches_Regular", "Total_Item_Investigations", "Total_Item_Requests", "Unique_Item_Investigations", "Unique_Item_Requests", "Unique_Title_Investigations", "Unique_Title_Requests", "Limit_Exceeded", "No_License" }),
            new("Exclude_Monthly_Details", OptionType.Toggle, Array.Empty<string>())
        },
        ["TR"] = new List<SpecialOption>
        {
            new("Data_Type", OptionType.Filter, new[] { "Book", "Journal", "Newspaper_or_Newsletter", "Other", "Report", "Thesis_or_Dissertation" }),
            new("Section_Type", OptionType.Filter, new[] { "Article", "Book", "Chapter", "Other", "Section" }),
            new("Access_Type", OptionType.Filter, new[] { "Controlled", "OA_Gold" }),
            new("Access_Method", OptionType.Filter, new[] { "Regular", "TDM" }),
            new("Metric_Type", OptionType.Filter, new[] { "Total_Item_Investigations", "Total_Item_Requests", "Unique_Item_Investigations", "Unique_Item_Requests", "Unique_Title_Investigations", "Unique_Title_Requests", "Limit_Exceeded", "No_License" }),
            new("YOP", OptionType.DateRange, Array.Empty<string>()),
            new("Exclude_Monthly_Details", OptionType.Toggle, Array.Empty<string>())
        },
        ["IR"] = new List<SpecialOption>
        {
            new("Data_Type", OptionType.Filter, new[] { "Article", "Book", "Book_Segment", "Dataset", "Journal", "Multimedia", "Newspaper_or_Newsletter", "Other", "Report", "Repository_Item", "Thesis_or_Dissertation" }),
            new("Access_Type", OptionType.Filter, new[] { "Controlled", "OA_Gold", "Other_Free_To_Read" }),
            new("Access_Method", OptionType.Filter, new[] { "Regular", "TDM" }),
            new("Metric_Type", OptionType.Filter, new[] { "Total_Item_Investigations", "Total_Item_Requests", "Unique_Item_Investigations", "Unique_Item_Requests", "Limit_Exceeded", "No_License" }),
            new("YOP", OptionType.DateRange, Array.Empty<string>()),
            new("Include_Parent_Details", OptionType.Toggle, Array.Empty<string>()),
            new("Include_Component_Details", OptionType.Toggle, Array.Empty<string>()),
            new("Exclude_Monthly_Details", OptionType.Toggle, Array.Empty<string>())
        }
    };

    #endregion

    [ObservableProperty]
    private bool _isLoading;

    [ObservableProperty]
    private string _status = "Select vendors, report type, and options to fetch special reports";

    [ObservableProperty]
    private ObservableCollection<VendorCheckItem> _vendors = new();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CurrentOptions))]
    private string _selectedReportType = "PR";

    public static string[] MasterReports => FetchViewModel.MasterReports;

    [ObservableProperty]
    private DateTimeOffset _beginDate = new(new DateTime(DateTime.Now.Year, 1, 1));

    [ObservableProperty]
    private DateTimeOffset _endDate = new(new DateTime(DateTime.Now.Year, Math.Max(DateTime.Now.Month - 1, 1), 1));

    [ObservableProperty]
    private int _yopStart = 2000;

    [ObservableProperty]
    private int _yopEnd = DateTime.Now.Year;

    [ObservableProperty]
    private bool _useYopFilter;

    [ObservableProperty]
    private ObservableCollection<FilterSelection> _activeFilters = new();

    [ObservableProperty]
    private bool _excludeMonthlyDetails;

    [ObservableProperty]
    private bool _includeParentDetails;

    [ObservableProperty]
    private bool _includeComponentDetails;

    [ObservableProperty]
    private string _outputDirectory = string.Empty;

    [ObservableProperty]
    private double _progress;

    [ObservableProperty]
    private ObservableCollection<FetchResultItem> _results = new();

    [ObservableProperty]
    private int _successCount;

    [ObservableProperty]
    private int _failCount;

    // Current options based on selected report type
    public List<SpecialOption> CurrentOptions => ReportTypeOptions.TryGetValue(SelectedReportType, out var opts) 
        ? opts.Where(o => o.Type == OptionType.Filter).ToList() 
        : new List<SpecialOption>();

    public FetchSpecialViewModel(IVendorRepository vendorRepo, ISettingsService settingsService)
    {
        _vendorRepo = vendorRepo;
        _settingsService = settingsService;
    }

    partial void OnSelectedReportTypeChanged(string value)
    {
        // Reset filters when report type changes
        ActiveFilters.Clear();
        UseYopFilter = false;
        ExcludeMonthlyDetails = false;
        IncludeParentDetails = false;
        IncludeComponentDetails = false;
        OnPropertyChanged(nameof(CurrentOptions));
    }

    [RelayCommand]
    private async Task LoadAsync()
    {
        try
        {
            // Load user settings
            _settings = await _settingsService.LoadAsync();
            
            // Apply settings
            OutputDirectory = ResolveOutputDirectory(_settings.OtherDirectory);
            
            var vendors = await _vendorRepo.GetAllAsync();
            Vendors = new ObservableCollection<VendorCheckItem>(
                vendors
                    .Where(v => !v.IsNonSushi && !string.IsNullOrWhiteSpace(v.BaseUrl))
                    .Select(v => new VendorCheckItem { Vendor = v, IsSelected = false }));

            Status = Vendors.Count > 0
                ? $"Found {Vendors.Count} SUSHI-enabled vendor(s). Configure options and click Fetch."
                : "No SUSHI vendors configured. Add vendors with SUSHI URLs first.";
                
            Log.Information("Loaded settings for special fetch: OutputDir={Dir}", OutputDirectory);
        }
        catch (Exception ex)
        {
            Status = $"Error loading vendors: {ex.Message}";
            Log.Error(ex, "Failed to load vendors for special fetch");
        }
    }
    
    // Resolve relative paths to absolute paths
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
    private void AddFilter(string optionName)
    {
        if (ActiveFilters.Any(f => f.OptionName == optionName))
            return;

        var option = CurrentOptions.FirstOrDefault(o => o.Name == optionName);
        if (option is null) return;

        ActiveFilters.Add(new FilterSelection
        {
            OptionName = optionName,
            AvailableValues = new ObservableCollection<string>(option.Values),
            SelectedValues = new ObservableCollection<string>()
        });
    }

    [RelayCommand]
    private void RemoveFilter(string optionName)
    {
        var filter = ActiveFilters.FirstOrDefault(f => f.OptionName == optionName);
        if (filter != null)
        {
            ActiveFilters.Remove(filter);
        }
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

        if (EndDate < BeginDate)
        {
            Status = "End date must be after begin date";
            return;
        }

        IsLoading = true;
        Results.Clear();
        Progress = 0;
        SuccessCount = 0;
        FailCount = 0;
        _cts = new CancellationTokenSource();

        try
        {
            var beginDateTime = new DateTime(BeginDate.Year, BeginDate.Month, 1);
            var endDateTime = new DateTime(EndDate.Year, EndDate.Month, DateTime.DaysInMonth(EndDate.Year, EndDate.Month));

            var customParams = BuildCustomParameters();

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

            var fetchResults = await fetchService.FetchWithCustomParametersAsync(
                selectedVendors,
                SelectedReportType,
                beginDateTime,
                endDateTime,
                customParams,
                ExcludeMonthlyDetails,
                progressHandler,
                _cts.Token);

            foreach (var result in fetchResults)
            {
                Results.Add(new FetchResultItem
                {
                    VendorName = result.VendorName,
                    ReportType = result.ReportType + " (Special)",
                    Success = result.Success,
                    Message = result.Success ? result.Message : result.Error,
                    FilePath = result.TsvFilePath
                });

                if (result.Success) SuccessCount++;
                else FailCount++;
            }

            Status = $"Completed: {SuccessCount} succeeded, {FailCount} failed. Files saved to: {OutputDirectory}";
            Progress = 100;

            Log.Information("Special fetch complete: {Success}/{Total} reports", SuccessCount, fetchResults.Count);
        }
        catch (OperationCanceledException)
        {
            Status = "Fetch cancelled";
        }
        catch (Exception ex)
        {
            Status = $"Fetch error: {ex.Message}";
            Log.Error(ex, "Special fetch failed");
        }
        finally
        {
            IsLoading = false;
            _cts?.Dispose();
            _cts = null;
        }
    }

    private Dictionary<string, string> BuildCustomParameters()
    {
        var parameters = new Dictionary<string, string>();

        // Add filter parameters
        foreach (var filter in ActiveFilters)
        {
            if (filter.SelectedValues.Count > 0)
            {
                parameters[filter.OptionName.ToLower()] = string.Join("|", filter.SelectedValues);
            }
        }

        // Add YOP if enabled
        if (UseYopFilter && (SelectedReportType == "TR" || SelectedReportType == "IR"))
        {
            parameters["yop"] = $"{YopStart}-{YopEnd}";
        }

        // Add toggle parameters for IR
        if (SelectedReportType == "IR")
        {
            if (IncludeParentDetails)
                parameters["include_parent_details"] = "True";
            if (IncludeComponentDetails)
                parameters["include_component_details"] = "True";
        }

        return parameters;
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
            if (!Directory.Exists(OutputDirectory))
                Directory.CreateDirectory(OutputDirectory);
            System.Diagnostics.Process.Start("explorer.exe", OutputDirectory);
        }
        catch (Exception ex)
        {
            Status = $"Could not open folder: {ex.Message}";
        }
    }

    // Browse for output directory using folder picker
    [RelayCommand]
    private async Task BrowseOutputDirectoryAsync()
    {
        try
        {
            var folderPicker = new Windows.Storage.Pickers.FolderPicker();
            folderPicker.SuggestedStartLocation = Windows.Storage.Pickers.PickerLocationId.DocumentsLibrary;
            folderPicker.FileTypeFilter.Add("*");

            var window = App.Current.MainWindow;
            var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(window);
            WinRT.Interop.InitializeWithWindow.Initialize(folderPicker, hwnd);

            var folder = await folderPicker.PickSingleFolderAsync();
            if (folder != null)
            {
                OutputDirectory = folder.Path;
                Log.Information("Output directory changed to: {Path}", OutputDirectory);
            }
        }
        catch (Exception ex)
        {
            Status = $"Error selecting folder: {ex.Message}";
            Log.Error(ex, "Failed to browse for output directory");
        }
    }
}

// Types of special options
public enum OptionType
{
    Filter,
    DateRange,
    Toggle
}

// Defines a special report option
public class SpecialOption
{
    public string Name { get; }
    public OptionType Type { get; }
    public string[] Values { get; }

    public SpecialOption(string name, OptionType type, string[] values)
    {
        Name = name;
        Type = type;
        Values = values;
    }
}

// Active filter selection with values
public partial class FilterSelection : ObservableObject
{
    public string OptionName { get; set; } = string.Empty;
    public ObservableCollection<string> AvailableValues { get; set; } = new();
    
    [ObservableProperty]
    private ObservableCollection<string> _selectedValues = new();

    public void ToggleValue(string value)
    {
        if (SelectedValues.Contains(value))
            SelectedValues.Remove(value);
        else
            SelectedValues.Add(value);
    }
}

