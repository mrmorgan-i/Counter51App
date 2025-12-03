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
using Counter51.Infrastructure.Import;
using Microsoft.UI.Xaml;
using Serilog;
using Windows.Storage.Pickers;

namespace Counter51.App.ViewModels;

/// <summary>
/// ViewModel for Import page
/// </summary>
public partial class ImportViewModel : ObservableObject
{
    private readonly IVendorRepository _vendorRepo;
    private readonly ImportService _importService;
    private CancellationTokenSource? _cts;

    [ObservableProperty]
    private bool _isLoading;

    [ObservableProperty]
    private string _status = "Select files to import";

    [ObservableProperty]
    private ObservableCollection<string> _selectedFiles = new();

    [ObservableProperty]
    private ObservableCollection<string> _vendorNames = new();

    [ObservableProperty]
    private string _selectedVendor = string.Empty;

    [ObservableProperty]
    private double _progress;

    [ObservableProperty]
    private ObservableCollection<ImportResultItem> _results = new();

    public XamlRoot? XamlRoot { get; set; }

    public ImportViewModel(IVendorRepository vendorRepo, ImportService importService)
    {
        _vendorRepo = vendorRepo;
        _importService = importService;
    }

    [RelayCommand]
    private async Task LoadAsync()
    {
        try
        {
            var vendors = await _vendorRepo.GetAllAsync();
            VendorNames = new ObservableCollection<string>(vendors.Select(v => v.Name));

            if (VendorNames.Count > 0 && string.IsNullOrEmpty(SelectedVendor))
            {
                SelectedVendor = VendorNames[0];
            }
        }
        catch (Exception ex)
        {
            Status = $"Error loading vendors: {ex.Message}";
            Log.Error(ex, "Failed to load vendors for import");
        }
    }

    [RelayCommand]
    private async Task BrowseFilesAsync()
    {
        try
        {
            var picker = new FileOpenPicker();
            picker.SuggestedStartLocation = PickerLocationId.DocumentsLibrary;
            picker.FileTypeFilter.Add(".tsv");
            picker.FileTypeFilter.Add(".txt");
            picker.FileTypeFilter.Add(".json");

            var window = App.Current.MainWindow;
            if (window is null) return;

            var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(window);
            WinRT.Interop.InitializeWithWindow.Initialize(picker, hwnd);

            var files = await picker.PickMultipleFilesAsync();

            if (files is not null && files.Count > 0)
            {
                SelectedFiles = new ObservableCollection<string>(files.Select(f => f.Path));
                Status = $"Selected {SelectedFiles.Count} file(s)";
            }
        }
        catch (Exception ex)
        {
            Status = $"Error selecting files: {ex.Message}";
            Log.Error(ex, "Failed to browse files");
        }
    }

    [RelayCommand]
    private void RemoveFile(string filePath)
    {
        SelectedFiles.Remove(filePath);
        Status = SelectedFiles.Count > 0
            ? $"Selected {SelectedFiles.Count} file(s)"
            : "Select files to import";
    }

    [RelayCommand]
    private void ClearFiles()
    {
        SelectedFiles.Clear();
        Results.Clear();
        Status = "Select files to import";
        Progress = 0;
    }

    [RelayCommand]
    private async Task ImportAsync()
    {
        if (SelectedFiles.Count == 0)
        {
            Status = "No files selected";
            return;
        }

        if (string.IsNullOrWhiteSpace(SelectedVendor))
        {
            Status = "Please select a vendor";
            return;
        }

        IsLoading = true;
        Results.Clear();
        Progress = 0;
        _cts = new CancellationTokenSource();

        try
        {
            var progressHandler = new Progress<ImportProgress>(p =>
            {
                Progress = p.Percentage;
                Status = $"Importing {p.FileName} ({p.CurrentFile}/{p.TotalFiles})";
            });

            var importResults = await _importService.ImportMultipleAsync(
                SelectedFiles,
                SelectedVendor,
                progressHandler,
                _cts.Token);

            foreach (var result in importResults)
            {
                Results.Add(new ImportResultItem
                {
                    FileName = result.FileName,
                    ReportType = result.ReportType,
                    RecordsImported = result.RecordsImported,
                    Success = result.Success,
                    Error = result.Error
                });
            }

            var successCount = importResults.Count(r => r.Success);
            var totalRecords = importResults.Where(r => r.Success).Sum(r => r.RecordsImported);

            Status = $"Imported {successCount}/{importResults.Count} files ({totalRecords:N0} records)";
            Progress = 100;

            Log.Information("Import complete: {Success}/{Total} files, {Records} records",
                successCount, importResults.Count, totalRecords);
        }
        catch (OperationCanceledException)
        {
            Status = "Import cancelled";
        }
        catch (Exception ex)
        {
            Status = $"Import error: {ex.Message}";
            Log.Error(ex, "Import failed");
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
}

// Display item for import results
public class ImportResultItem
{
    public string FileName { get; set; } = string.Empty;
    public string ReportType { get; set; } = string.Empty;
    public int RecordsImported { get; set; }
    public bool Success { get; set; }
    public string? Error { get; set; }

    public string StatusIcon => Success ? "✓" : "✗";

    public string StatusText => Success
        ? $"{ReportType}: {RecordsImported:N0} records"
        : $"Error: {Error}";
}
