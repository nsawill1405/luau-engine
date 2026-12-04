using System.Globalization;
using Avalonia.Data.Converters;
using Avalonia.Media;
using LuauEngine.Editor.Core.Models;

namespace LuauEngine.Editor.Converters;

public sealed class SceneNodeKindBrushConverter : IValueConverter
{
    private static readonly SolidColorBrush SceneBrush = new(Color.Parse("#FF8B3D"));
    private static readonly SolidColorBrush CameraBrush = new(Color.Parse("#B69CFF"));
    private static readonly SolidColorBrush LightBrush = new(Color.Parse("#E7B75F"));
    private static readonly SolidColorBrush MeshBrush = new(Color.Parse("#9EA7AD"));
    private static readonly SolidColorBrush SpriteBrush = new(Color.Parse("#74C69D"));
    private static readonly SolidColorBrush EmptyBrush = new(Color.Parse("#AAA59D"));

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
