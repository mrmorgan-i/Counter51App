using System;
using Counter51.App.ViewModels;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace Counter51.App.Views;

/// <summary>
/// Fetch page for SUSHI reports
/// </summary>
public sealed partial class FetchPage : Page
{
    public FetchViewModel ViewModel { get; }

    public FetchPage()
    {
        ViewModel = App.Current.Services.GetRequiredService<FetchViewModel>();
        InitializeComponent();
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        await ViewModel.LoadCommand.ExecuteAsync(null);
    }
}
