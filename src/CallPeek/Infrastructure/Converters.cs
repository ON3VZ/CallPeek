using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;

namespace CallPeek.Infrastructure;

public sealed class HealthToBrushConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var key = value is Health h ? h switch
        {
            Health.Ok => "SuccessBrush",
            Health.Warning => "WarningBrush",
            Health.Error => "DangerBrush",
            _ => "TextMutedBrush",
        } : "TextMutedBrush";
        return Application.Current.TryFindResource(key) as Brush ?? Brushes.Gray;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => Binding.DoNothing;
}

public sealed class BoolToVisibilityConverter : IValueConverter
{
    public bool Invert { get; set; }

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var b = value switch
        {
            bool v => v,
            string s => !string.IsNullOrWhiteSpace(s),
            _ => value is not null,
        };
        return b ^ Invert ? Visibility.Visible : Visibility.Collapsed;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => Binding.DoNothing;
}
