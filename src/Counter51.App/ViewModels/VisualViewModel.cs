using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Counter51.Core.Constants;
using Counter51.Core.Interfaces;
using Serilog;
using Windows.Storage.Pickers;

namespace Counter51.App.ViewModels;

/// <summary>
/// ViewModel for Visual/Charts page
/// </summary>
public partial class VisualViewModel : ObservableObject
{
    private readonly IReportQueryService _queryService;
    private readonly ICostRepository _costRepo;
    private readonly IVendorRepository _vendorRepo;

    [ObservableProperty]
    private bool _isLoading;

    [ObservableProperty]
    private string _status = "Select data and create visualizations";

    public ObservableCollection<ReportTypeInfo> ReportTypes { get; } = new(CounterConstants.AllReportTypes);

    [ObservableProperty]
    private ReportTypeInfo _selectedReportType = CounterConstants.AllReportTypes[0];

    [ObservableProperty]
    private ObservableCollection<string> _vendors = new();

    [ObservableProperty]
    private string _selectedVendor = string.Empty;

    [ObservableProperty]
    private int _year = DateTime.Now.Year;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsBarChart))]
    [NotifyPropertyChangedFor(nameof(IsLineChart))]
    private string _chartType = "Bar";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowTopNSpinner))]
    [NotifyPropertyChangedFor(nameof(ShowCostOptions))]
    [NotifyPropertyChangedFor(nameof(CanUseLineChart))]
    private string _calculationType = "Monthly";

    public string[] CalculationTypes => new[] { "Monthly", "Top N", "Cost Ratio" };

    [ObservableProperty]
    private int _topN = 10;

    public bool ShowTopNSpinner => CalculationType == "Top N";
    public bool ShowCostOptions => CalculationType == "Cost Ratio";
    
    public bool CanUseLineChart => CalculationType == "Monthly";

    [ObservableProperty]
    private string _costField = "Local Currency";

    public string[] CostFields => new[] { "Original Currency", "Local Currency", "Local With Tax" };

    public bool IsBarChart => ChartType == "Bar" || !CanUseLineChart;
    public bool IsLineChart => ChartType == "Line" && CanUseLineChart;

    [ObservableProperty]
    private ObservableCollection<ChartDataPoint> _chartData = new();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FormattedTotal))]
    private long _totalUsage;

    [ObservableProperty]
    private string _totalLabel = "Total:";

    [ObservableProperty]
    private bool _isCostRatioMode;

    public string FormattedTotal => IsCostRatioMode 
        ? $"${TotalUsage / 100m:F2}" 
        : TotalUsage.ToString("N0");

    [ObservableProperty]
    private string _lineChartPath = string.Empty;

    public VisualViewModel(
        IReportQueryService queryService,
        ICostRepository costRepo,
        IVendorRepository vendorRepo)
    {
        _queryService = queryService;
        _costRepo = costRepo;
        _vendorRepo = vendorRepo;
    }

    // When calculation type changes, force Bar chart for categorical data types
    partial void OnCalculationTypeChanged(string value)
    {
        if (value != "Monthly" && ChartType == "Line")
        {
            ChartType = "Bar";
        }
        
        OnPropertyChanged(nameof(IsBarChart));
        OnPropertyChanged(nameof(IsLineChart));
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
            SelectedVendor = vendorNames[0];
        }
        catch (Exception ex)
        {
            Status = $"Error loading: {ex.Message}";
            Log.Error(ex, "Failed to load vendors for visualization");
        }
    }

    [RelayCommand]
    private async Task CreateChartAsync()
    {
        IsLoading = true;
        ChartData.Clear();
        TotalUsage = 0;
        LineChartPath = string.Empty;

        try
        {
            List<ChartDataPoint> dataPoints;

            switch (CalculationType)
            {
                case "Top N":
                    dataPoints = await CreateTopNChartAsync();
                    break;
                case "Cost Ratio":
                    dataPoints = await CreateCostRatioChartAsync();
                    break;
                default:
                    dataPoints = await CreateMonthlyChartAsync();
                    break;
            }

            if (!dataPoints.Any())
            {
                Status = "No data found for the selected criteria";
                return;
            }

            // Calculate max for bar/line sizes
            var maxValue = dataPoints.Max(d => d.Value);
            if (maxValue == 0) maxValue = 1;

            const int chartHeight = 250;
            var isCostRatio = CalculationType == "Cost Ratio";
            foreach (var dp in dataPoints)
            {
                dp.BarWidth = (double)dp.Value / maxValue * 400;
                dp.LineY = chartHeight - (double)dp.Value / maxValue * chartHeight;
                dp.DisplayValue = isCostRatio 
                    ? (dp.CostPerUse > 0 ? $"${dp.CostPerUse:F2}" : "$0")
                    : dp.Value.ToString("N0");
            }

            ChartData = new ObservableCollection<ChartDataPoint>(dataPoints);

            if (CalculationType == "Cost Ratio")
            {
                IsCostRatioMode = true;
                var validPoints = dataPoints.Where(d => d.CostPerUse > 0).ToList();
                var avgCostPerUse = validPoints.Any() ? validPoints.Average(d => d.CostPerUse) : 0;
                TotalUsage = (long)(avgCostPerUse * 100); // Scaled for display
                TotalLabel = "Avg Cost/Use:";
                Status = $"Created chart with {dataPoints.Count} months (avg ${avgCostPerUse:F2} per use)";
            }
            else
            {
                IsCostRatioMode = false;
                TotalUsage = dataPoints.Sum(d => d.Value);
                TotalLabel = "Total:";
                Status = $"Created chart with {dataPoints.Count} data points ({TotalUsage:N0} total)";
            }

            LineChartPath = GenerateLineChartPath(dataPoints, 50, chartHeight);
        }
        catch (Exception ex)
        {
            Status = $"Error creating chart: {ex.Message}";
            Log.Error(ex, "Failed to create chart");
        }
        finally
        {
            IsLoading = false;
        }
    }

    private async Task<List<ChartDataPoint>> CreateMonthlyChartAsync()
    {
        var vendorFilter = SelectedVendor == "(All Vendors)" ? null : SelectedVendor;
        var monthNames = new[] { "", "Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec" };

        var monthlyData = await _queryService.GetMonthlyTotalsAsync(
            SelectedReportType.Id,
            vendorFilter,
            Year);

        return Enumerable.Range(1, 12)
            .Select(m => new ChartDataPoint
            {
                Label = monthNames[m],
                Value = monthlyData.GetValueOrDefault(m),
                SortKey = m
            })
            .ToList();
    }

    private async Task<List<ChartDataPoint>> CreateTopNChartAsync()
    {
        var vendorFilter = SelectedVendor == "(All Vendors)" ? null : SelectedVendor;

        var topItems = await _queryService.GetTopItemsAsync(
            SelectedReportType.Id,
            vendorFilter,
            Year,
            TopN);

        return topItems
            .Select((item, idx) => new ChartDataPoint
            {
                Label = TruncateLabel(item.Name, 30),
                Value = item.TotalUsage,
                SortKey = idx
            })
            .ToList();
    }

    private async Task<List<ChartDataPoint>> CreateCostRatioChartAsync()
    {
        var vendorFilter = SelectedVendor == "(All Vendors)" ? null : SelectedVendor;
        var monthNames = new[] { "", "Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec" };

        var monthlyUsage = await _queryService.GetMonthlyTotalsAsync(
            SelectedReportType.Id,
            vendorFilter,
            Year);

        // Get costs
        var costs = await _costRepo.GetAsync();
        var relevantCosts = costs.Where(c => c.Year == Year);
        if (vendorFilter != null)
            relevantCosts = relevantCosts.Where(c => c.Vendor == vendorFilter);

        var costByMonth = new Dictionary<int, decimal>();
        foreach (var c in relevantCosts)
        {
            var costValue = CostField switch
            {
                "Original Currency" => c.CostInOriginalCurrency,
                "Local With Tax" => c.CostInLocalCurrencyWithTax,
                _ => c.CostInLocalCurrency
            };
            costByMonth[c.Month] = costByMonth.GetValueOrDefault(c.Month) + costValue;
        }

        // Calculate cost per use
        return Enumerable.Range(1, 12)
            .Select(m =>
            {
                var usage = monthlyUsage.GetValueOrDefault(m);
                var cost = costByMonth.GetValueOrDefault(m);
                var costPerUse = usage > 0 ? cost / usage : 0;

                return new ChartDataPoint
                {
                    Label = monthNames[m],
                    Value = (long)(costPerUse * 100),
                    CostPerUse = costPerUse,
                    SortKey = m
                };
            })
            .ToList();
    }

    private string GenerateLineChartPath(List<ChartDataPoint> data, int pointWidth, int maxHeight)
    {
        if (data.Count < 2) return string.Empty;

        var maxValue = data.Max(d => d.Value);
        if (maxValue == 0) maxValue = 1;

        var sb = new StringBuilder();

        for (int i = 0; i < data.Count; i++)
        {
            var x = i * pointWidth + pointWidth / 2;
            var y = maxHeight - (int)((double)data[i].Value / maxValue * maxHeight);

            if (i == 0)
                sb.Append($"M {x},{y}");
            else
                sb.Append($" L {x},{y}");
        }

        return sb.ToString();
    }

    private string TruncateLabel(string label, int maxLength)
    {
        if (string.IsNullOrEmpty(label)) return "";
        return label.Length <= maxLength ? label : label.Substring(0, maxLength - 3) + "...";
    }

    [RelayCommand]
    private async Task ExportAsync()
    {
        if (!ChartData.Any())
        {
            Status = "No data to export";
            return;
        }

        try
        {
            var picker = new FileSavePicker();
            picker.SuggestedStartLocation = PickerLocationId.DocumentsLibrary;
            picker.FileTypeChoices.Add("CSV File", new[] { ".csv" });
            picker.SuggestedFileName = $"Counter51_Chart_{SelectedReportType.Id}_{Year}_{CalculationType}";

            var window = App.Current.MainWindow;
            if (window is null) return;

            var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(window);
            WinRT.Interop.InitializeWithWindow.Initialize(picker, hwnd);

            var file = await picker.PickSaveFileAsync();
            if (file is null) return;

            var lines = new List<string>();

            if (CalculationType == "Cost Ratio")
            {
                lines.Add("Label,Cost_Per_Use");
                lines.AddRange(ChartData.Select(d => $"\"{d.Label}\",{d.CostPerUse:F4}"));
            }
            else
            {
                lines.Add("Label,Value");
                lines.AddRange(ChartData.Select(d => $"\"{d.Label}\",{d.Value}"));
            }

            await File.WriteAllLinesAsync(file.Path, lines);

            Status = $"Exported to {file.Name}";
            Log.Information("Exported chart data to {Path}", file.Path);
        }
        catch (Exception ex)
        {
            Status = $"Export error: {ex.Message}";
            Log.Error(ex, "Failed to export chart");
        }
    }
}

// Data point for charts
public class ChartDataPoint
{
    public string Label { get; set; } = string.Empty;
    public long Value { get; set; }
    public decimal CostPerUse { get; set; }
    public int SortKey { get; set; }
    public double BarWidth { get; set; }
    public double LineY { get; set; }
    public string DisplayValue { get; set; } = string.Empty;
}
