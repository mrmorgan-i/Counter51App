using System;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Data;

namespace Counter51.App.Converters;

/// <summary>
/// Converts null/non-null to Visibility
/// </summary>
public class NullToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language)
    {
        return value == null ? Visibility.Collapsed : Visibility.Visible;
    }

    public object ConvertBack(object value, Type targetType, object parameter, string language)
    {
        throw new NotImplementedException();
    }
}

