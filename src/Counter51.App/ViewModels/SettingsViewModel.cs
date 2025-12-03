using System;
using System.IO;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Counter51.Core.Interfaces;
using Counter51.Core.Models;
using Microsoft.UI.Xaml;
using Serilog;
using Windows.Storage.Pickers;

namespace Counter51.App.ViewModels;

/// <summary>
/// ViewModel for Settings page
/// </summary>
public partial class SettingsViewModel : ObservableObject
{
    private readonly ISettingsService _settingsService;

    [ObservableProperty]
    private bool _isLoading;

    [ObservableProperty]
    private string _status = string.Empty;

    [ObservableProperty]
    private string _appVersion = "1.0.0";

    [ObservableProperty]
    private string _databasePath = string.Empty;

    [ObservableProperty]
    private string _logPath = string.Empty;

    [ObservableProperty]
    private string _yearlyDirectory = string.Empty;

    [ObservableProperty]
    private string _otherDirectory = string.Empty;

    [ObservableProperty]
    private int _requestTimeout = 120;

    [ObservableProperty]
    private int _requestInterval = 3;

    [ObservableProperty]
    private string _userAgent = "Counter51App/1.0 (Windows)";

    [ObservableProperty]
    private string _defaultCurrency = "USD";

    [ObservableProperty]
    private int _concurrentVendors = 3;

    [ObservableProperty]
    private int _concurrentReports = 4;

    [ObservableProperty]
    private bool _showDebugMessages;

    [ObservableProperty]
    private string _theme = "System";

    public SettingsViewModel(ISettingsService settingsService)
    {
        _settingsService = settingsService;
    }

    [RelayCommand]
    private async Task LoadAsync()
    {
        IsLoading = true;

        try
        {
            var settings = await _settingsService.LoadAsync();

            YearlyDirectory = ResolveToAbsolutePath(settings.YearlyDirectory);
            OtherDirectory = ResolveToAbsolutePath(settings.OtherDirectory);
            RequestTimeout = settings.RequestTimeout;
            RequestInterval = settings.RequestInterval;
            UserAgent = settings.UserAgent;
            DefaultCurrency = settings.DefaultCurrency;
            ConcurrentVendors = settings.ConcurrentVendors;
            ConcurrentReports = settings.ConcurrentReports;
            ShowDebugMessages = settings.ShowDebugMessages;
            Theme = settings.Theme ?? "System";

            var appData = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Counter51App");
            DatabasePath = Path.Combine(appData, "counter51.db");
            LogPath = Path.Combine(appData, "logs");

            Status = "Settings loaded";
        }
        catch (Exception ex)
        {
            Status = $"Error loading settings: {ex.Message}";
            Log.Error(ex, "Failed to load settings");
        }
        finally
        {
            IsLoading = false;
        }
    }
    
    // Resolve relative paths to absolute paths.
    private static string ResolveToAbsolutePath(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                "Counter51");
        }
        
        if (Path.IsPathRooted(path))
            return path;
            
        var baseDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            "Counter51");
        return Path.GetFullPath(Path.Combine(baseDir, path.TrimStart('.', '/', '\\')));
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        IsLoading = true;

        try
        {
            var settings = new AppSettings
            {
                YearlyDirectory = YearlyDirectory,
                OtherDirectory = OtherDirectory,
                RequestTimeout = RequestTimeout,
                RequestInterval = RequestInterval,
                UserAgent = UserAgent,
                DefaultCurrency = DefaultCurrency,
                ConcurrentVendors = ConcurrentVendors,
                ConcurrentReports = ConcurrentReports,
                ShowDebugMessages = ShowDebugMessages,
                Theme = Theme
            };

            await _settingsService.SaveAsync(settings);
            ApplyTheme(Theme);
            Status = "Settings saved";
            Log.Information("Settings saved");
        }
        catch (Exception ex)
        {
            Status = $"Error saving: {ex.Message}";
            Log.Error(ex, "Failed to save settings");
        }
        finally
        {
            IsLoading = false;
        }
    }

    [RelayCommand]
    private async Task BrowseYearlyAsync()
    {
        var folder = await BrowseFolderAsync();
        if (folder is not null)
        {
            YearlyDirectory = folder;
        }
    }

    [RelayCommand]
    private async Task BrowseOtherAsync()
    {
        var folder = await BrowseFolderAsync();
        if (folder is not null)
        {
            OtherDirectory = folder;
        }
    }

    private async Task<string?> BrowseFolderAsync()
    {
        try
        {
            var picker = new FolderPicker();
            picker.SuggestedStartLocation = PickerLocationId.DocumentsLibrary;
            picker.FileTypeFilter.Add("*");

            var window = App.Current.MainWindow;
            if (window is null) return null;

            var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(window);
            WinRT.Interop.InitializeWithWindow.Initialize(picker, hwnd);

            var folder = await picker.PickSingleFolderAsync();
            return folder?.Path;
        }
        catch (Exception ex)
        {
            Status = $"Error selecting folder: {ex.Message}";
            Log.Error(ex, "Failed to browse for folder");
            return null;
        }
    }

    [RelayCommand]
    private void OpenDatabaseFolder()
    {
        try
        {
            var folder = Path.GetDirectoryName(DatabasePath);
            if (!string.IsNullOrEmpty(folder) && Directory.Exists(folder))
            {
                System.Diagnostics.Process.Start("explorer.exe", folder);
            }
        }
        catch (Exception ex)
        {
            Status = $"Error opening folder: {ex.Message}";
        }
    }

    [RelayCommand]
    private void OpenLogFolder()
    {
        try
        {
            if (!string.IsNullOrEmpty(LogPath) && Directory.Exists(LogPath))
            {
                System.Diagnostics.Process.Start("explorer.exe", LogPath);
            }
        }
        catch (Exception ex)
        {
            Status = $"Error opening folder: {ex.Message}";
        }
    }

    [RelayCommand]
    private void ResetDefaults()
    {
        var defaults = new AppSettings();
        YearlyDirectory = ResolveToAbsolutePath(defaults.YearlyDirectory);
        OtherDirectory = ResolveToAbsolutePath(defaults.OtherDirectory);
        RequestTimeout = defaults.RequestTimeout;
        RequestInterval = defaults.RequestInterval;
        UserAgent = defaults.UserAgent;
        DefaultCurrency = defaults.DefaultCurrency;
        ConcurrentVendors = defaults.ConcurrentVendors;
        ConcurrentReports = defaults.ConcurrentReports;
        ShowDebugMessages = defaults.ShowDebugMessages;
        Theme = defaults.Theme ?? "System";
        Status = "Settings reset to defaults (click Save to apply)";
    }

    partial void OnThemeChanged(string value)
    {
        ApplyTheme(value);
    }

    private static void ApplyTheme(string theme)
    {
        var window = App.Current.MainWindow;
        if (window?.Content is not FrameworkElement rootElement) return;

        var requestedTheme = theme switch
        {
            "Dark" => ElementTheme.Dark,
            "Light" => ElementTheme.Light,
            _ => ElementTheme.Default
        };

        rootElement.RequestedTheme = requestedTheme;
    }
}
