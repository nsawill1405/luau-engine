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

    private static readonly Geometry TilemapIcon = Geometry.Parse(
        "M2,2 H14 V14 H2 Z M6,2 V14 M10,2 V14 M2,6 H14 M2,10 H14");

    private static readonly Geometry SpriteAnimatorIcon = Geometry.Parse(
        "M2,3.5 H14 V12.5 H2 Z M2,6 H14 M2,10 H14 M5,3.5 V6 M11,3.5 V6 M5,10 V12.5 M11,10 V12.5 "
        + "M7,7 L10,8 L7,9 Z");

    private static readonly Geometry ParticleIcon = Geometry.Parse(
        "M8,1.8 L9.3,6.1 L13.6,7.4 L9.3,8.7 L8,13 L6.7,8.7 L2.4,7.4 L6.7,6.1 Z "
        + "M12.6,1.8 L13.2,3.6 L15,4.2 L13.2,4.8 L12.6,6.6 L12,4.8 L10.2,4.2 L12,3.6 Z");

    private static readonly Geometry AudioIcon = Geometry.Parse(
        "M2.2,6.3 H5.2 L9,3.4 V12.6 L5.2,9.7 H2.2 Z M11,5.7 C12.1,6.8 12.1,9.2 11,10.3 "
        + "M12.7,4 C14.7,6 14.7,10 12.7,12");

    private static readonly Geometry NetworkPlayerIcon = Geometry.Parse(
        "M8,2 A2.2,2.2 0 1 0 8,6.4 A2.2,2.2 0 1 0 8,2 M4,13.8 C4,10.8 12,10.8 12,13.8 "
        + "M12.8,4.2 H14.8 M13.8,3.2 V5.2");

    private static readonly Geometry ScriptIcon = Geometry.Parse(
        "M4,1.8 H10.8 L13.8,4.8 V14.2 H4 Z M6.3,8 L8.1,9.8 L6.3,11.6 M9.3,11.7 H11.6");

    private static readonly Geometry RigidbodyIcon = Geometry.Parse(
        "M8,2.2 A3.1,3.1 0 1 0 8,8.4 A3.1,3.1 0 1 0 8,2.2 M8,8.8 V13.8 M5.8,11.7 L8,14 L10.2,11.7");

    private static readonly Geometry ColliderIcon = Geometry.Parse(
        "M3,6 V3 H6 M10,3 H13 V6 M13,10 V13 H10 M6,13 H3 V10 M5.5,5.5 H10.5 V10.5 H5.5 Z");

    private static readonly Geometry PointLightIcon = Geometry.Parse(
        "M8,4.4 A3.6,3.6 0 1 0 8,11.6 A3.6,3.6 0 1 0 8,4.4 M8,1.4 V2.8 M8,13.2 V14.6 "
        + "M1.4,8 H2.8 M13.2,8 H14.6 M3.3,3.3 L4.3,4.3 M11.7,11.7 L12.7,12.7 "
        + "M12.7,3.3 L11.7,4.3 M4.3,11.7 L3.3,12.7");

    private static readonly Geometry SpotLightIcon = Geometry.Parse(
        "M5.2,2.2 H10.8 L13.8,13.8 H2.2 Z M6.4,5.2 H9.6 M8,2.2 V13.8");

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
                SceneNodeKind.Tilemap => TilemapIcon,
                SceneNodeKind.SpriteAnimator => SpriteAnimatorIcon,
                SceneNodeKind.ParticleEmitter => ParticleIcon,
                SceneNodeKind.AudioSource => AudioIcon,
                SceneNodeKind.NetworkPlayer => NetworkPlayerIcon,
                SceneNodeKind.Script => ScriptIcon,
                SceneNodeKind.Rigidbody => RigidbodyIcon,
                SceneNodeKind.Collider => ColliderIcon,
                SceneNodeKind.PointLight => PointLightIcon,
                SceneNodeKind.SpotLight => SpotLightIcon,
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
