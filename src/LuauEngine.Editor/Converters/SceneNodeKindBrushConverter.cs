using System.Globalization;
using Avalonia.Data.Converters;
using Avalonia.Media;
using LuauEngine.Editor.Core.Models;

namespace LuauEngine.Editor.Converters;

public sealed class SceneNodeKindBrushConverter : IValueConverter
{
    private static readonly SolidColorBrush SceneBrush = new(Color.Parse("#38BDF8"));
    private static readonly SolidColorBrush CameraBrush = new(Color.Parse("#9B7BFF"));
    private static readonly SolidColorBrush LightBrush = new(Color.Parse("#E5B567"));
    private static readonly SolidColorBrush MeshBrush = new(Color.Parse("#42C6D9"));
    private static readonly SolidColorBrush SpriteBrush = new(Color.Parse("#48C78E"));
    private static readonly SolidColorBrush EmptyBrush = new(Color.Parse("#8492A6"));

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return value switch
        {
            SceneNodeKind.SceneRoot => SceneBrush,
            SceneNodeKind.Camera => CameraBrush,
            SceneNodeKind.DirectionalLight => LightBrush,
            SceneNodeKind.Mesh => MeshBrush,
            SceneNodeKind.Sprite => SpriteBrush,
            _ => EmptyBrush
        };
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotSupportedException();
    }
}
