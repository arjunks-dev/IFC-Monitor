using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;
using IFCMonitor.Models;

namespace IFCMonitor.Converters;

/// <summary>
/// Maps <see cref="MonitorStatus"/> values to dashboard accent brushes.
/// </summary>
public sealed class StatusToBrushConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not MonitorStatus status)
        {
            return new SolidColorBrush(Color.FromRgb(0x9E, 0x9E, 0x9E));
        }

        var color = status switch
        {
            MonitorStatus.Healthy => Color.FromRgb(0x2E, 0x7D, 0x32),
            MonitorStatus.Waiting => Color.FromRgb(0xF9, 0xA8, 0x25),
            MonitorStatus.Restarting => Color.FromRgb(0xEF, 0x6C, 0x00),
            MonitorStatus.Failed => Color.FromRgb(0xC6, 0x28, 0x28),
            MonitorStatus.Stopped => Color.FromRgb(0x75, 0x75, 0x75),
            _ => Color.FromRgb(0x9E, 0x9E, 0x9E)
        };

        return new SolidColorBrush(color);
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
