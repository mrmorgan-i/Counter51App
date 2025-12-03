using System;
using Counter51.App.ViewModels;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace Counter51.App.Views;

/// <summary>
/// Visual/Charts page for data visualization
/// </summary>
public sealed partial class VisualPage : Page
{
    public VisualViewModel ViewModel { get; }

    public VisualPage()
    {
        ViewModel = App.Current.Services.GetRequiredService<VisualViewModel>();
        InitializeComponent();
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        await ViewModel.LoadCommand.ExecuteAsync(null);
    }
}
