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

        if (sceneObject.GetComponent<LightComponent>() is LightComponent light)
        {
            return light.Kind switch
            {
                LightKind.Point => SceneNodeKind.PointLight,
                LightKind.Spot => SceneNodeKind.SpotLight,
                _ => SceneNodeKind.DirectionalLight
            };
        }

        if (sceneObject.GetComponent<ScreenGuiComponent>() is not null)
        {
            return SceneNodeKind.ScreenGui;
        }

        if (sceneObject.GetComponent<GuiElementComponent>() is not null)
        {
            return SceneNodeKind.GuiElement;
        }

        if (sceneObject.GetComponent<TilemapComponent>() is not null)
        {
            return SceneNodeKind.Tilemap;
        }

        if (sceneObject.GetComponent<SpriteAnimatorComponent>() is not null)
        {
            return SceneNodeKind.SpriteAnimator;
        }

        if (sceneObject.GetComponent<SpriteRendererComponent>() is not null)
        {
            return SceneNodeKind.Sprite;
        }

        if (sceneObject.GetComponent<MeshRendererComponent>() is not null)
        {
            return SceneNodeKind.Mesh;
        }

        if (sceneObject.GetComponent<ParticleEmitterComponent>() is not null)
        {
            return SceneNodeKind.ParticleEmitter;
        }

        if (sceneObject.GetComponent<AudioSourceComponent>() is not null)
        {
            return SceneNodeKind.AudioSource;
        }

        if (sceneObject.GetComponent<NetworkPlayerComponent>() is not null)
        {
            return SceneNodeKind.NetworkPlayer;
        }

        if (sceneObject.GetComponent<ScriptComponent>() is not null)
        {
            return SceneNodeKind.Script;
        }

        if (sceneObject.GetComponent<RigidbodyComponent>() is not null ||
            sceneObject.GetComponent<Rigidbody2DComponent>() is not null)
        {
            return SceneNodeKind.Rigidbody;
        }

        if (sceneObject.GetComponent<ColliderComponent>() is not null ||
            sceneObject.GetComponent<Collider2DComponent>() is not null)
        {
            return SceneNodeKind.Collider;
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
            SceneNodeKind.Tilemap => "Tilemap",
            SceneNodeKind.SpriteAnimator => "Sprite Animator",
            SceneNodeKind.ParticleEmitter => "Particles",
            SceneNodeKind.AudioSource => "Audio Source",
            SceneNodeKind.NetworkPlayer => "Network Player",
            SceneNodeKind.Script => "Script",
            SceneNodeKind.Rigidbody => "Rigidbody",
            SceneNodeKind.Collider => "Collider",
            SceneNodeKind.PointLight => "Point Light",
            SceneNodeKind.SpotLight => "Spot Light",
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
            SceneNodeKind.Tilemap => "Tilemap",
            SceneNodeKind.SpriteAnimator => "Sprite Animator",
            SceneNodeKind.ParticleEmitter => "Particles",
            SceneNodeKind.AudioSource => "Audio Source",
            SceneNodeKind.NetworkPlayer => "Network Player",
            SceneNodeKind.Script => "Script",
            SceneNodeKind.Rigidbody => "Rigidbody",
            SceneNodeKind.Collider => "Collider",
            SceneNodeKind.PointLight => "Point Light",
            SceneNodeKind.SpotLight => "Spot Light",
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
