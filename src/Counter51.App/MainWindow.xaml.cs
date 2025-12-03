using System;
using Counter51.App.Views;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Serilog;

namespace Counter51.App;

/// <summary>
/// Main application window with navigation
/// </summary>
public sealed partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();

        var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
        var windowId = Microsoft.UI.Win32Interop.GetWindowIdFromWindow(hwnd);
        var appWindow = Microsoft.UI.Windowing.AppWindow.GetFromWindowId(windowId);
        appWindow.Resize(new Windows.Graphics.SizeInt32(1400, 900));

        // Navigate to default page
        NavView.SelectedItem = NavView.MenuItems[0];
    }

    private void NavView_SelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (args.IsSettingsSelected)
        {
            ContentFrame.Navigate(typeof(SettingsPage));
            Log.Information("Navigated to Settings");
            return;
        }

        if (args.SelectedItem is NavigationViewItem item)
        {
            var tag = item.Tag?.ToString();
            Type? pageType = tag switch
            {
                "vendors" => typeof(VendorsPage),
                "fetch" => typeof(FetchPage),
                "fetchspecial" => typeof(FetchSpecialPage),
                "import" => typeof(ImportPage),
                "search" => typeof(SearchPage),
                "costs" => typeof(CostsPage),
                "visual" => typeof(VisualPage),
                _ => null
            };

            if (pageType is not null)
            {
                ContentFrame.Navigate(pageType);
                Log.Information("Navigated to {Page}", tag);
            }
        }
    }
}
