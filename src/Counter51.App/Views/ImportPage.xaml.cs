using System;
using Counter51.App.ViewModels;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace Counter51.App.Views;

/// <summary>
/// Import page for COUNTER 5.1 reports
/// </summary>
public sealed partial class ImportPage : Page
{
    public ImportViewModel ViewModel { get; }

    public ImportPage()
    {
        ViewModel = App.Current.Services.GetRequiredService<ImportViewModel>();
        InitializeComponent();
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        ViewModel.XamlRoot = this.Content.XamlRoot;
        await ViewModel.LoadCommand.ExecuteAsync(null);
    }
}
