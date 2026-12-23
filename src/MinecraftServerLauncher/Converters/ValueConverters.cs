using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using MinecraftServerLauncher.Models;

namespace MinecraftServerLauncher.Converters;

public class ServerStateToBrushConverter : IValueConverter
{
    private static readonly SolidColorBrush Offline = new(Color.FromRgb(107, 114, 128));
    private static readonly SolidColorBrush Starting = new(Color.FromRgb(245, 158, 11));
    private static readonly SolidColorBrush Online = new(Color.FromRgb(34, 197, 94));
    private static readonly SolidColorBrush Stopping = new(Color.FromRgb(249, 115, 22));
    private static readonly SolidColorBrush Crashed = new(Color.FromRgb(239, 68, 68));

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        return value is ServerState state
            ? state switch
            {
                ServerState.Online => Online,
                ServerState.Starting => Starting,
                ServerState.Stopping => Stopping,
                ServerState.Crashed => Crashed,
                _ => Offline
            }
            : Offline;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

public class ConsoleLevelToBrushConverter : IValueConverter
{
    private static readonly SolidColorBrush Info = new(Color.FromRgb(226, 232, 240));
    private static readonly SolidColorBrush Warn = new(Color.FromRgb(251, 191, 36));
    private static readonly SolidColorBrush Error = new(Color.FromRgb(248, 113, 113));
    private static readonly SolidColorBrush Command = new(Color.FromRgb(96, 165, 250));
    private static readonly SolidColorBrush SystemMsg = new(Color.FromRgb(148, 163, 184));
    private static readonly SolidColorBrush Success = new(Color.FromRgb(74, 222, 128));

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        return value is ConsoleLineLevel level
            ? level switch
            {
                ConsoleLineLevel.Warn => Warn,
                ConsoleLineLevel.Error => Error,
                ConsoleLineLevel.Command => Command,
                ConsoleLineLevel.System => SystemMsg,
                ConsoleLineLevel.Success => Success,
                _ => Info
            }
            : Info;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

public class BoolToVisibilityConverter : IValueConverter
{
    public bool Invert { get; set; }

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        bool flag = value is bool b && b;
        if (Invert) flag = !flag;
        return flag ? Visibility.Visible : Visibility.Collapsed;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

public class NullToVisibilityConverter : IValueConverter
{
    public bool Invert { get; set; }

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        bool isNotNull = value != null;
        if (Invert) isNotNull = !isNotNull;
        return isNotNull ? Visibility.Visible : Visibility.Collapsed;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

public class StringEqualsToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var current = value?.ToString() ?? string.Empty;
        var expected = parameter?.ToString() ?? string.Empty;
        return current.Equals(expected, StringComparison.OrdinalIgnoreCase)
            ? Visibility.Visible
            : Visibility.Collapsed;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

public class BackupTypeIconConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is true ? "🤖" : "💾";

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
