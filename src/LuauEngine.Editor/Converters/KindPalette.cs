using Avalonia.Media;
using LuauEngine.Editor.Core.Models;

namespace LuauEngine.Editor.Converters;

public static class KindPalette
{
    public static readonly SolidColorBrush SceneBrush = new(Color.Parse("#4DA3FF"));
    public static readonly SolidColorBrush EmptyBrush = new(Color.Parse("#A0A7B8"));
    public static readonly SolidColorBrush CameraBrush = new(Color.Parse("#4ED4F0"));
    public static readonly SolidColorBrush LightBrush = new(Color.Parse("#F6C945"));
    public static readonly SolidColorBrush MeshBrush = new(Color.Parse("#5CA8FF"));
    public static readonly SolidColorBrush SpriteBrush = new(Color.Parse("#FF78B4"));
    public static readonly SolidColorBrush ScriptBrush = new(Color.Parse("#47D19A"));
    public static readonly SolidColorBrush NetworkBrush = new(Color.Parse("#34D399"));
    public static readonly SolidColorBrush PhysicsBrush = new(Color.Parse("#8B9EF8"));
    public static readonly SolidColorBrush AudioBrush = new(Color.Parse("#E39BD0"));
    public static readonly SolidColorBrush PostBrush = new(Color.Parse("#FB923C"));
    public static readonly SolidColorBrush ScreenGuiBrush = new(Color.Parse("#38BDF8"));
    public static readonly SolidColorBrush GuiElementBrush = new(Color.Parse("#A78BFA"));
    public static readonly SolidColorBrush TilemapBrush = new(Color.Parse("#22C55E"));
    public static readonly SolidColorBrush AnimationBrush = new(Color.Parse("#F97316"));
    public static readonly SolidColorBrush ParticleBrush = new(Color.Parse("#FACC15"));
    public static readonly SolidColorBrush ColliderBrush = new(Color.Parse("#94A3B8"));
    public static readonly SolidColorBrush CoreBrush = new(Color.Parse("#6F7789"));

    public static SolidColorBrush ForKind(SceneNodeKind kind)
    {
        return kind switch
        {
            SceneNodeKind.SceneRoot => SceneBrush,
            SceneNodeKind.Camera => CameraBrush,
            SceneNodeKind.DirectionalLight => LightBrush,
            SceneNodeKind.Mesh => MeshBrush,
            SceneNodeKind.Sprite => SpriteBrush,
            SceneNodeKind.ScreenGui => ScreenGuiBrush,
            SceneNodeKind.GuiElement => GuiElementBrush,
            SceneNodeKind.Tilemap => TilemapBrush,
            SceneNodeKind.SpriteAnimator => AnimationBrush,
            SceneNodeKind.ParticleEmitter => ParticleBrush,
            SceneNodeKind.AudioSource => AudioBrush,
            SceneNodeKind.NetworkPlayer => NetworkBrush,
            SceneNodeKind.Script => ScriptBrush,
            SceneNodeKind.Rigidbody => PhysicsBrush,
            SceneNodeKind.Collider => ColliderBrush,
            SceneNodeKind.PointLight => LightBrush,
            SceneNodeKind.SpotLight => LightBrush,
            _ => EmptyBrush
        };
    }
}
