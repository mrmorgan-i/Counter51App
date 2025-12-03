using System;
using Counter51.App.ViewModels;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace Counter51.App.Views;

/// <summary>
/// Vendor management page
/// </summary>
public sealed partial class VendorsPage : Page
{
    public VendorsViewModel ViewModel { get; }

    public VendorsPage()
    {
        ViewModel = App.Current.Services.GetRequiredService<VendorsViewModel>();
        InitializeComponent();
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        await ViewModel.LoadCommand.ExecuteAsync(null);
    }
}
