using System.Globalization;
using Avalonia.Data.Converters;
using Avalonia.Media;

namespace LuauEngine.Editor.Converters;

public sealed class HexColorBrushConverter : IValueConverter
{
    private static readonly SolidColorBrush FallbackBrush = new(Colors.Black);

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is string text && Color.TryParse(text, out Color color))
        {
            return new SolidColorBrush(color);
        }

        return FallbackBrush;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotSupportedException();
    }
}
