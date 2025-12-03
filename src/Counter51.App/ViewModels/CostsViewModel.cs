using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Counter51.Core.Enums;
using Counter51.Core.Interfaces;
using Counter51.Core.Models;
using Serilog;

namespace Counter51.App.ViewModels;

/// <summary>
/// ViewModel for Costs page
/// </summary>
public partial class CostsViewModel : ObservableObject
{
    private readonly ICostRepository _costRepo;
    private readonly IVendorRepository _vendorRepo;

    [ObservableProperty]
    private bool _isLoading;

    [ObservableProperty]
    private string _status = string.Empty;

    [ObservableProperty]
    private ObservableCollection<CostEntry> _costs = new();

    [ObservableProperty]
    private CostEntry? _selectedCost;

    [ObservableProperty]
    private ObservableCollection<string> _vendors = new();

    [ObservableProperty]
    private string _editVendor = string.Empty;

    [ObservableProperty]
    private string _editName = string.Empty;

    [ObservableProperty]
    private string _editReportType = "TR";

    [ObservableProperty]
    private int _editStartYear = DateTime.Now.Year;

    [ObservableProperty]
    private int _editStartMonth = 1;

    [ObservableProperty]
    private int _editEndYear = DateTime.Now.Year;

    [ObservableProperty]
    private int _editEndMonth = 12;

    [ObservableProperty]
    private double _editCostOriginal;

    [ObservableProperty]
    private string _editCurrency = "USD";

    [ObservableProperty]
    private double _editCostLocal;

    [ObservableProperty]
    private double _editCostWithTax;

    public CostsViewModel(ICostRepository costRepo, IVendorRepository vendorRepo)
    {
        _costRepo = costRepo;
        _vendorRepo = vendorRepo;
    }

    partial void OnSelectedCostChanged(CostEntry? value)
    {
        if (value is null)
        {
            ClearForm();
            return;
        }

        EditVendor = value.Vendor;
        EditName = value.Name;
        EditReportType = value.ReportType.ToString();
        EditStartYear = value.Year;
        EditStartMonth = value.Month;
        EditEndYear = value.Year;
        EditEndMonth = value.Month;
        EditCostOriginal = (double)value.CostInOriginalCurrency;
        EditCurrency = value.OriginalCurrency;
        EditCostLocal = (double)value.CostInLocalCurrency;
        EditCostWithTax = (double)value.CostInLocalCurrencyWithTax;
    }

    [RelayCommand]
    private async Task LoadAsync()
    {
        IsLoading = true;

        try
        {
            // Load vendors
            var vendorList = await _vendorRepo.GetAllAsync();
            Vendors = new ObservableCollection<string>(
                vendorList.Select(v => v.Name).OrderBy(n => n));

            // Load costs
            var costs = await _costRepo.GetAsync();
            Costs = new ObservableCollection<CostEntry>(costs);

            Status = $"Loaded {Costs.Count} cost entries";
        }
        catch (Exception ex)
        {
            Status = $"Error loading: {ex.Message}";
            Log.Error(ex, "Failed to load costs");
        }
        finally
        {
            IsLoading = false;
        }
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        if (string.IsNullOrWhiteSpace(EditVendor))
        {
            Status = "Vendor is required";
            return;
        }

        if (string.IsNullOrWhiteSpace(EditName))
        {
            Status = "Name is required";
            return;
        }

        var startDate = new DateTime(EditStartYear, EditStartMonth, 1);
        var endDate = new DateTime(EditEndYear, EditEndMonth, 1);
        
        if (startDate > endDate)
        {
            Status = "Start date must be before end date";
            return;
        }

        IsLoading = true;

        try
        {
            var reportType = Enum.TryParse<ReportType>(EditReportType, out var rt) ? rt : ReportType.TR;

            var numMonths = ((EditEndYear - EditStartYear) * 12) + (EditEndMonth - EditStartMonth) + 1;
            
            var costPerMonthOriginal = (decimal)EditCostOriginal / numMonths;
            var costPerMonthLocal = (decimal)EditCostLocal / numMonths;
            var costPerMonthWithTax = (decimal)EditCostWithTax / numMonths;

            var savedCount = 0;
            CostEntry? lastSaved = null;

            // Create/update cost entry for each month
            for (int i = 0; i < numMonths; i++)
            {
                var monthDate = startDate.AddMonths(i);
                
                var cost = new CostEntry
                {
                    Vendor = EditVendor,
                    Name = EditName,
                    ReportType = reportType,
                    Year = monthDate.Year,
                    Month = monthDate.Month,
                    CostInOriginalCurrency = costPerMonthOriginal,
                    OriginalCurrency = EditCurrency,
                    CostInLocalCurrency = costPerMonthLocal,
                    CostInLocalCurrencyWithTax = costPerMonthWithTax,
                    UpdatedAt = DateTime.UtcNow
                };

                lastSaved = await _costRepo.UpsertAsync(cost);
                savedCount++;
            }

            // Refresh the list
            var costs = await _costRepo.GetAsync();
            Costs = new ObservableCollection<CostEntry>(costs);

            Status = numMonths == 1 
                ? "Cost saved for 1 month" 
                : $"Cost distributed across {numMonths} months (${EditCostOriginal / numMonths:F2}/month)";
            
            SelectedCost = lastSaved;
        }
        catch (Exception ex)
        {
            Status = $"Error saving: {ex.Message}";
            Log.Error(ex, "Failed to save cost");
        }
        finally
        {
            IsLoading = false;
        }
    }

    [RelayCommand]
    private async Task DeleteAsync()
    {
        if (SelectedCost is null)
        {
            Status = "No cost selected";
            return;
        }

        IsLoading = true;

        try
        {
            await _costRepo.DeleteAsync(SelectedCost.Id);
            Costs.Remove(SelectedCost);
            SelectedCost = null;
            ClearForm();
            Status = "Cost deleted";
        }
        catch (Exception ex)
        {
            Status = $"Error deleting: {ex.Message}";
            Log.Error(ex, "Failed to delete cost");
        }
        finally
        {
            IsLoading = false;
        }
    }

    [RelayCommand]
    private void NewCost()
    {
        SelectedCost = null;
        ClearForm();
        Status = "Enter new cost details";
    }

    private void ClearForm()
    {
        EditVendor = string.Empty;
        EditName = string.Empty;
        EditReportType = "TR";
        EditStartYear = DateTime.Now.Year;
        EditStartMonth = 1;
        EditEndYear = DateTime.Now.Year;
        EditEndMonth = 12;
        EditCostOriginal = 0.0;
        EditCurrency = "USD";
        EditCostLocal = 0.0;
        EditCostWithTax = 0.0;
    }
}
