using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Counter51.Core.Interfaces;
using Counter51.Core.Models;
using Counter51.Infrastructure.Sushi;
using Serilog;

namespace Counter51.App.ViewModels;

/// <summary>
/// ViewModel for Vendors page
/// </summary>
public partial class VendorsViewModel : ObservableObject
{
    private readonly IVendorRepository _vendorRepo;

    [ObservableProperty]
    private ObservableCollection<Vendor> _vendors = [];

    [ObservableProperty]
    private Vendor? _selectedVendor;

    [ObservableProperty]
    private bool _isLoading;

    [ObservableProperty]
    private string _status = string.Empty;

    [ObservableProperty]
    private string _editName = string.Empty;

    [ObservableProperty]
    private string _editBaseUrl = string.Empty;

    [ObservableProperty]
    private string _editCustomerId = string.Empty;

    [ObservableProperty]
    private string _editRequestorId = string.Empty;

    [ObservableProperty]
    private string _editApiKey = string.Empty;

    [ObservableProperty]
    private string _editPlatform = string.Empty;

    [ObservableProperty]
    private bool _editIsNonSushi;

    [ObservableProperty]
    private string _editDescription = string.Empty;

    [ObservableProperty]
    private string _editCompanies = string.Empty;

    [ObservableProperty]
    private bool _isTestingConnection;

    [ObservableProperty]
    private bool _showTestResults;

    [ObservableProperty]
    private bool _testConnectionSuccess;

    [ObservableProperty]
    private string _testConnectionError = string.Empty;

    [ObservableProperty]
    private ObservableCollection<string> _supportedReports = new();

    // Report type display names for UI
    public static readonly Dictionary<string, string> ReportNames = new()
    {
        ["PR"] = "Platform Master Report",
        ["PR_P1"] = "Platform Usage",
        ["DR"] = "Database Master Report",
        ["DR_D1"] = "Database Search and Item Usage",
        ["DR_D2"] = "Database Access Denied",
        ["TR"] = "Title Master Report",
        ["TR_B1"] = "Book Requests (Controlled)",
        ["TR_B2"] = "Book Access Denied",
        ["TR_B3"] = "Book Usage by Access Type",
        ["TR_J1"] = "Journal Requests (Controlled)",
        ["TR_J2"] = "Journal Access Denied",
        ["TR_J3"] = "Journal Usage by Access Type",
        ["TR_J4"] = "Journal Requests by YOP",
        ["IR"] = "Item Master Report",
        ["IR_A1"] = "Journal Article Requests",
        ["IR_M1"] = "Multimedia Item Requests"
    };

    public VendorsViewModel(IVendorRepository vendorRepo)
    {
        _vendorRepo = vendorRepo;
    }

    partial void OnSelectedVendorChanged(Vendor? value)
    {
        ShowTestResults = false;
        TestConnectionSuccess = false;
        TestConnectionError = string.Empty;
        SupportedReports.Clear();

        if (value is null)
        {
            ClearForm();
            return;
        }

        EditName = value.Name;
        EditBaseUrl = value.BaseUrl ?? string.Empty;
        EditCustomerId = value.CustomerId ?? string.Empty;
        EditRequestorId = value.RequestorId ?? string.Empty;
        EditApiKey = value.ApiKey ?? string.Empty;
        EditPlatform = value.Platform ?? string.Empty;
        EditIsNonSushi = value.IsNonSushi;
        EditDescription = value.Description ?? string.Empty;
        EditCompanies = value.Companies ?? string.Empty;
    }

    [RelayCommand]
    private async Task LoadAsync()
    {
        IsLoading = true;
        Status = "Loading vendors...";

        try
        {
            var vendors = await _vendorRepo.GetAllAsync();
            Vendors = new ObservableCollection<Vendor>(vendors);
            Status = $"Loaded {Vendors.Count} vendors";
            Log.Information("Loaded {Count} vendors", Vendors.Count);
        }
        catch (Exception ex)
        {
            Status = $"Error: {ex.Message}";
            Log.Error(ex, "Failed to load vendors");
        }
        finally
        {
            IsLoading = false;
        }
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        if (string.IsNullOrWhiteSpace(EditName))
        {
            Status = "Vendor name is required";
            return;
        }

        IsLoading = true;
        Status = "Saving...";

        try
        {
            if (SelectedVendor is null)
            {
                // Create new vendor
                var vendor = new Vendor
                {
                    Name = EditName.Trim(),
                    BaseUrl = string.IsNullOrWhiteSpace(EditBaseUrl) ? null : EditBaseUrl.Trim(),
                    CustomerId = string.IsNullOrWhiteSpace(EditCustomerId) ? null : EditCustomerId.Trim(),
                    RequestorId = string.IsNullOrWhiteSpace(EditRequestorId) ? null : EditRequestorId.Trim(),
                    ApiKey = string.IsNullOrWhiteSpace(EditApiKey) ? null : EditApiKey.Trim(),
                    Platform = string.IsNullOrWhiteSpace(EditPlatform) ? null : EditPlatform.Trim(),
                    IsNonSushi = EditIsNonSushi,
                    Description = string.IsNullOrWhiteSpace(EditDescription) ? null : EditDescription.Trim(),
                    Companies = string.IsNullOrWhiteSpace(EditCompanies) ? null : EditCompanies.Trim()
                };

                await _vendorRepo.AddAsync(vendor);
                Status = "Vendor created";
                Log.Information("Created vendor: {Name}", vendor.Name);
            }
            else
            {
                // Update existing
                SelectedVendor.Name = EditName.Trim();
                SelectedVendor.BaseUrl = string.IsNullOrWhiteSpace(EditBaseUrl) ? null : EditBaseUrl.Trim();
                SelectedVendor.CustomerId = string.IsNullOrWhiteSpace(EditCustomerId) ? null : EditCustomerId.Trim();
                SelectedVendor.RequestorId = string.IsNullOrWhiteSpace(EditRequestorId) ? null : EditRequestorId.Trim();
                SelectedVendor.ApiKey = string.IsNullOrWhiteSpace(EditApiKey) ? null : EditApiKey.Trim();
                SelectedVendor.Platform = string.IsNullOrWhiteSpace(EditPlatform) ? null : EditPlatform.Trim();
                SelectedVendor.IsNonSushi = EditIsNonSushi;
                SelectedVendor.Description = string.IsNullOrWhiteSpace(EditDescription) ? null : EditDescription.Trim();
                SelectedVendor.Companies = string.IsNullOrWhiteSpace(EditCompanies) ? null : EditCompanies.Trim();

                await _vendorRepo.UpdateAsync(SelectedVendor);
                Status = "Vendor updated";
                Log.Information("Updated vendor: {Name}", SelectedVendor.Name);
            }

            await LoadAsync();
            ClearForm();
        }
        catch (Exception ex)
        {
            Status = $"Error: {ex.Message}";
            Log.Error(ex, "Failed to save vendor");
        }
        finally
        {
            IsLoading = false;
        }
    }

    [RelayCommand]
    private async Task DeleteAsync()
    {
        if (SelectedVendor is null)
        {
            Status = "Select a vendor to delete";
            return;
        }

        IsLoading = true;

        try
        {
            await _vendorRepo.DeleteAsync(SelectedVendor.Id);
            Status = "Vendor deleted";
            Log.Information("Deleted vendor: {Name}", SelectedVendor.Name);
            await LoadAsync();
            ClearForm();
        }
        catch (Exception ex)
        {
            Status = $"Error: {ex.Message}";
            Log.Error(ex, "Failed to delete vendor");
        }
        finally
        {
            IsLoading = false;
        }
    }

    [RelayCommand]
    private void NewVendor()
    {
        SelectedVendor = null;
        ClearForm();
        Status = "Enter new vendor details";
    }

    [RelayCommand]
    private async Task TestConnectionAsync()
    {
        // Build a vendor from the current form values
        var testVendor = new Vendor
        {
            Name = EditName,
            BaseUrl = EditBaseUrl,
            CustomerId = EditCustomerId,
            RequestorId = EditRequestorId,
            ApiKey = EditApiKey,
            Platform = EditPlatform
        };

        if (string.IsNullOrWhiteSpace(testVendor.BaseUrl))
        {
            Status = "Enter a SUSHI URL to test connection";
            return;
        }

        IsTestingConnection = true;
        ShowTestResults = false;
        Status = "Testing connection...";

        try
        {
            using var client = new SushiClient(timeoutSeconds: 30);
            var result = await client.GetSupportedReportsAsync(testVendor);

            if (result.Success)
            {
                TestConnectionSuccess = true;
                TestConnectionError = string.Empty;
                SupportedReports = new ObservableCollection<string>(result.SupportedReports);
                Status = $"Connection successful! {result.SupportedReports.Count} reports supported.";
                Log.Information("Test connection to {Vendor} succeeded: {Reports}", 
                    testVendor.Name, string.Join(", ", result.SupportedReports));
            }
            else
            {
                TestConnectionSuccess = false;
                TestConnectionError = result.Error ?? "Unknown error";
                SupportedReports.Clear();
                Status = $"Connection failed: {result.Error}";
                Log.Warning("Test connection to {Vendor} failed: {Error}", testVendor.Name, result.Error);
            }

            ShowTestResults = true;
        }
        catch (Exception ex)
        {
            TestConnectionSuccess = false;
            TestConnectionError = ex.Message;
            SupportedReports.Clear();
            ShowTestResults = true;
            Status = $"Connection error: {ex.Message}";
            Log.Error(ex, "Test connection failed");
        }
        finally
        {
            IsTestingConnection = false;
        }
    }

    [RelayCommand]
    private void DismissTestResults()
    {
        ShowTestResults = false;
    }

    // Get the display name for a report type
    public static string GetReportDisplayName(string reportId)
    {
        return ReportNames.TryGetValue(reportId.ToUpperInvariant(), out var name)
            ? $"{reportId} - {name}"
            : reportId;
    }

    private void ClearForm()
    {
        EditName = string.Empty;
        EditBaseUrl = string.Empty;
        EditCustomerId = string.Empty;
        EditRequestorId = string.Empty;
        EditApiKey = string.Empty;
        EditPlatform = string.Empty;
        EditIsNonSushi = false;
        EditDescription = string.Empty;
        EditCompanies = string.Empty;
    }
}

