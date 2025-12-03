using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Counter51.App.ViewModels;

namespace Counter51.App.Views;

/// <summary>
/// Page for fetching special reports with custom parameters
/// </summary>
public sealed partial class FetchSpecialPage : Page
{
    public FetchSpecialViewModel ViewModel { get; }

    public FetchSpecialPage()
    {
        ViewModel = App.Current.Services.GetRequiredService<FetchSpecialViewModel>();
        this.InitializeComponent();
        Loaded += OnLoaded;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        await ViewModel.LoadCommand.ExecuteAsync(null);
        UpdateUIForReportType();
    }

    private void ReportTypeCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        UpdateUIForReportType();
    }

    private void UpdateUIForReportType()
    {
        if (ParentDetailsCheck is null || ComponentDetailsCheck is null || YopPanel is null)
            return;

        var isIR = ViewModel.SelectedReportType == "IR";
        var hasTRorIR = ViewModel.SelectedReportType == "TR" || ViewModel.SelectedReportType == "IR";

        ParentDetailsCheck.IsEnabled = isIR;
        ComponentDetailsCheck.IsEnabled = isIR;
        YopPanel.Visibility = hasTRorIR ? Visibility.Visible : Visibility.Collapsed;
    }
}
