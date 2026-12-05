using System.Globalization;
using Avalonia.Data.Converters;
using Avalonia.Media;

namespace LuauEngine.Editor.Converters;

public sealed class PeerColorConverter : IValueConverter
{
    private static readonly SolidColorBrush[] PeerBrushes =
    {
        new(Color.Parse("#3FCF8E")),
        new(Color.Parse("#F2C94C")),
        new(Color.Parse("#FF7AA8")),
        new(Color.Parse("#5ED1E8")),
        new(Color.Parse("#B48CFF")),
        new(Color.Parse("#F08A4B"))
    };

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not int peerId)
        {
            return PeerBrushes[0];
        }

        var index = Math.Abs(peerId % PeerBrushes.Length);
        return PeerBrushes[index];
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotSupportedException();
    }
}
