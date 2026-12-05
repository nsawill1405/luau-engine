using System.Globalization;
using Avalonia.Data.Converters;
using Avalonia.Media;
using LuauEngine.Editor.Core.Models;

namespace LuauEngine.Editor.Converters;

public sealed class SceneNodeKindGeometryConverter : IValueConverter
{
    private static readonly Geometry WorkspaceIcon = Geometry.Parse(
        "M8,1.8 A6.2,6.2 0 1,0 8,14.2 A6.2,6.2 0 1,0 8,1.8 M2,8 H14 "
        + "M8,1.8 C10.4,4.1 10.4,11.9 8,14.2 M8,1.8 C5.6,4.1 5.6,11.9 8,14.2");

    private static readonly Geometry CameraIcon = Geometry.Parse(
        "M1.8,4.6 H10.2 V11.4 H1.8 Z M10.2,6.8 L14.2,4.8 V11.2 L10.2,9.2 Z");

    private static readonly Geometry LightIcon = Geometry.Parse(
        "M8,5.1 A2.9,2.9 0 1,0 8,10.9 A2.9,2.9 0 1,0 8,5.1 "
        + "M8,1.5 V3.2 M8,12.8 V14.5 M1.5,8 H3.2 M12.8,8 H14.5 "
        + "M3.4,3.4 L4.6,4.6 M11.4,11.4 L12.6,12.6 M12.6,3.4 L11.4,4.6 M4.6,11.4 L3.4,12.6");

    private static readonly Geometry MeshIcon = Geometry.Parse(
        "M8,1.6 L13.8,4.9 V11.1 L8,14.4 L2.2,11.1 V4.9 Z M8,8 L13.8,4.9 M8,8 L2.2,4.9 M8,8 V14.4");

    private static readonly Geometry SpriteIcon = Geometry.Parse(
        "M2,2.5 H14 V13.5 H2 Z M2.5,11.2 L6,7.8 L8.8,10.5 L11,8.5 L13.5,11.2");

    private static readonly Geometry ScreenGuiIcon = Geometry.Parse(
        "M1.8,2.5 H14.2 V11.2 H1.8 Z M5.5,13.8 H10.5 M8,11.2 V13.8");

    private static readonly Geometry GuiElementIcon = Geometry.Parse(
        "M2.2,3 H13.8 V13 H2.2 Z M4.5,6.2 H11.5 M4.5,9.5 H9.2");

    private static readonly Geometry FolderIcon = Geometry.Parse(
        "M1.8,3.6 H6.4 L8,5.4 H14.2 V12.6 H1.8 Z");

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is SceneNodeKind kind)
        {
            return kind switch
            {
                SceneNodeKind.SceneRoot => WorkspaceIcon,
                SceneNodeKind.Camera => CameraIcon,
                SceneNodeKind.DirectionalLight => LightIcon,
                SceneNodeKind.Mesh => MeshIcon,
                SceneNodeKind.Sprite => SpriteIcon,
                SceneNodeKind.ScreenGui => ScreenGuiIcon,
                SceneNodeKind.GuiElement => GuiElementIcon,
                _ => FolderIcon
            };
        }

        return FolderIcon;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotSupportedException();
    }
}
