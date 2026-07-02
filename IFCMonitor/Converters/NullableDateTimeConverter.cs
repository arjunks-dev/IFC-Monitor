using System.Globalization;
using System.Windows.Data;

namespace IFCMonitor.Converters;

/// <summary>
/// Formats nullable <see cref="DateTime"/> values for the dashboard.
/// </summary>
public sealed class NullableDateTimeConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is DateTime dateTime)
        {
            return dateTime.ToString("yyyy-MM-dd HH:mm:ss", culture);
        }

        return "—";
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
