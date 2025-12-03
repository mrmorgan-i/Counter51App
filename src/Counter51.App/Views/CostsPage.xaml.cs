using System;
using Counter51.App.ViewModels;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace Counter51.App.Views;

/// <summary>
/// Costs page for managing subscription costs
/// </summary>
public sealed partial class CostsPage : Page
{
    public CostsViewModel ViewModel { get; }

    public CostsPage()
    {
        ViewModel = App.Current.Services.GetRequiredService<CostsViewModel>();
        InitializeComponent();
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        await ViewModel.LoadCommand.ExecuteAsync(null);
    }
}
