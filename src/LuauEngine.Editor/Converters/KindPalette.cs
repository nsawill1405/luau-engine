using Avalonia.Media;
using LuauEngine.Editor.Core.Models;

namespace LuauEngine.Editor.Converters;

public static class KindPalette
{
    public static readonly SolidColorBrush SceneBrush = new(Color.Parse("#9AA3AE"));
    public static readonly SolidColorBrush EmptyBrush = new(Color.Parse("#9AA3AE"));
    public static readonly SolidColorBrush CameraBrush = new(Color.Parse("#5ED1E8"));
    public static readonly SolidColorBrush LightBrush = new(Color.Parse("#F2C94C"));
    public static readonly SolidColorBrush MeshBrush = new(Color.Parse("#F08A4B"));
    public static readonly SolidColorBrush SpriteBrush = new(Color.Parse("#FF7AA8"));
    public static readonly SolidColorBrush ScriptBrush = new(Color.Parse("#B48CFF"));
    public static readonly SolidColorBrush NetworkBrush = new(Color.Parse("#3FCF8E"));
    public static readonly SolidColorBrush PhysicsBrush = new(Color.Parse("#7FA8B8"));
    public static readonly SolidColorBrush AudioBrush = new(Color.Parse("#E39BD0"));
    public static readonly SolidColorBrush CoreBrush = new(Color.Parse("#6B7480"));

    public static SolidColorBrush ForKind(SceneNodeKind kind)
    {
        return kind switch
        {
            SceneNodeKind.SceneRoot => SceneBrush,
            SceneNodeKind.Camera => CameraBrush,
            SceneNodeKind.DirectionalLight => LightBrush,
            SceneNodeKind.Mesh => MeshBrush,
            SceneNodeKind.Sprite => SpriteBrush,
            _ => EmptyBrush
        };
    }
}
