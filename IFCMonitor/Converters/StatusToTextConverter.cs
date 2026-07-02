using System.Globalization;
using System.Windows.Data;
using IFCMonitor.Models;

namespace IFCMonitor.Converters;

/// <summary>
/// Maps <see cref="MonitorStatus"/> values to display text.
/// </summary>
public sealed class StatusToTextConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return value is MonitorStatus status ? status.ToString() : "Unknown";
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
