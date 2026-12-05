using LuauEngine.Scene;

namespace LuauEngine.Editor.Core.Models;

public static class SceneNodeKinds
{
    public static SceneNodeKind FromObject(SceneObject sceneObject)
    {
        ArgumentNullException.ThrowIfNull(sceneObject);

        if (sceneObject.GetComponent<CameraComponent>() is not null)
        {
            return SceneNodeKind.Camera;
        }

        if (sceneObject.GetComponent<LightComponent>() is not null)
        {
            return SceneNodeKind.DirectionalLight;
        }

        if (sceneObject.GetComponent<MeshRendererComponent>() is not null)
        {
            return SceneNodeKind.Mesh;
        }

        if (sceneObject.GetComponent<SpriteRendererComponent>() is not null)
        {
            return SceneNodeKind.Sprite;
        }

        if (sceneObject.GetComponent<ScreenGuiComponent>() is not null)
        {
            return SceneNodeKind.ScreenGui;
        }

        if (sceneObject.GetComponent<GuiElementComponent>() is not null)
        {
            return SceneNodeKind.GuiElement;
        }

        return SceneNodeKind.Empty;
    }

    public static SceneNodeKind Parse(string kindText)
    {
        return kindText switch
        {
            "Camera" => SceneNodeKind.Camera,
            "DirectionalLight" => SceneNodeKind.DirectionalLight,
            "Sprite" => SceneNodeKind.Sprite,
            "Mesh" => SceneNodeKind.Mesh,
            "ScreenGui" => SceneNodeKind.ScreenGui,
            "GuiElement" => SceneNodeKind.GuiElement,
            _ => SceneNodeKind.Empty
        };
    }

    public static string DefaultName(SceneNodeKind kind)
    {
        return kind switch
        {
            SceneNodeKind.Camera => "Camera",
            SceneNodeKind.DirectionalLight => "Directional Light",
            SceneNodeKind.Sprite => "Sprite",
            SceneNodeKind.Mesh => "Mesh",
            SceneNodeKind.ScreenGui => "ScreenGui",
            SceneNodeKind.GuiElement => "Frame",
            _ => "Empty Entity"
        };
    }

    public static string DisplayText(SceneNodeKind kind)
    {
        return kind switch
        {
            SceneNodeKind.SceneRoot => "Scene",
            SceneNodeKind.Empty => "Empty",
            SceneNodeKind.Camera => "Camera",
            SceneNodeKind.DirectionalLight => "Light",
            SceneNodeKind.Sprite => "Sprite",
            SceneNodeKind.Mesh => "Mesh",
            SceneNodeKind.ScreenGui => "ScreenGui",
            SceneNodeKind.GuiElement => "UI Element",
            _ => "Unknown"
        };
    }

    public static EngineComponent? CreateKindComponent(SceneNodeKind kind)
    {
        return kind switch
        {
            SceneNodeKind.Camera => new CameraComponent(),
            SceneNodeKind.DirectionalLight => new LightComponent { Kind = LightKind.Directional },
            SceneNodeKind.Sprite => new SpriteRendererComponent(),
            SceneNodeKind.Mesh => new MeshRendererComponent(),
            SceneNodeKind.ScreenGui => new ScreenGuiComponent(),
            SceneNodeKind.GuiElement => new GuiElementComponent(),
            _ => null
        };
    }
}
