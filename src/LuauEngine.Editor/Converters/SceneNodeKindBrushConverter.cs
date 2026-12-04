using System.Globalization;
using Avalonia.Data.Converters;
using Avalonia.Media;
using LuauEngine.Editor.Core.Models;

namespace LuauEngine.Editor.Converters;

public sealed class SceneNodeKindBrushConverter : IValueConverter
{
    private static readonly SolidColorBrush SceneBrush = new(Color.Parse("#3FB950"));
    private static readonly SolidColorBrush CameraBrush = new(Color.Parse("#A371F7"));
    private static readonly SolidColorBrush LightBrush = new(Color.Parse("#D29922"));
    private static readonly SolidColorBrush MeshBrush = new(Color.Parse("#39C5CF"));
    private static readonly SolidColorBrush SpriteBrush = new(Color.Parse("#3FB950"));
    private static readonly SolidColorBrush EmptyBrush = new(Color.Parse("#8B949E"));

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
