using System.Globalization;
using Avalonia.Data.Converters;
using LuauEngine.Editor.Core.Models;
using LuauEngine.Scene;

namespace LuauEngine.Editor.Converters;

public sealed class SceneComponentBrushConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not SceneComponent sceneComponent)
        {
            return KindPalette.CoreBrush;
        }

        return sceneComponent.Component switch
        {
            TransformComponent => KindPalette.CoreBrush,
            CameraComponent => KindPalette.CameraBrush,
            LightComponent => KindPalette.LightBrush,
            MeshRendererComponent => KindPalette.MeshBrush,
            SpriteRendererComponent => KindPalette.SpriteBrush,
            ScriptComponent => KindPalette.ScriptBrush,
            NetworkReplicationComponent => KindPalette.NetworkBrush,
            RigidbodyComponent => KindPalette.PhysicsBrush,
            ColliderComponent => KindPalette.PhysicsBrush,
            Rigidbody2DComponent => KindPalette.PhysicsBrush,
            Collider2DComponent => KindPalette.PhysicsBrush,
            AudioSourceComponent => KindPalette.AudioBrush,
            AudioListenerComponent => KindPalette.AudioBrush,
            PostProcessingComponent => KindPalette.PostBrush,
            ScreenGuiComponent => KindPalette.ScreenGuiBrush,
            GuiElementComponent => KindPalette.GuiElementBrush,
            _ => KindPalette.CoreBrush
        };
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotSupportedException();
    }
}
