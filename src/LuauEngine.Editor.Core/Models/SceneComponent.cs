using LuauEngine.Scene;

namespace LuauEngine.Editor.Core.Models;

public sealed class SceneComponent
{
    public SceneComponent(string name, string category, EngineComponent component)
    {
        ArgumentNullException.ThrowIfNull(component);
        Name = name;
        Category = category;
        Component = component;
    }

    public string Name { get; }

    public string Category { get; }

    public EngineComponent Component { get; }

    public static SceneComponent Describe(EngineComponent component)
    {
        ArgumentNullException.ThrowIfNull(component);

        return component switch
        {
            TransformComponent => new SceneComponent("Transform", "Core", component),
            CameraComponent => new SceneComponent("Camera", "Object", component),
            LightComponent => new SceneComponent("Light", "Object", component),
            ParticleEmitterComponent => new SceneComponent("Particle Emitter", "VFX", component),
            MeshRendererComponent => new SceneComponent("Mesh", "Object", component),
            SpriteRendererComponent => new SceneComponent("Sprite", "Object", component),
            TilemapComponent => new SceneComponent("Tilemap", "Object", component),
            SpriteAnimatorComponent => new SceneComponent("Sprite Animator", "Object", component),
            ScriptComponent => new SceneComponent("Luau Script", "Scripting", component),
            NetworkReplicationComponent => new SceneComponent("Network Replication", "Network", component),
            NetworkPlayerComponent => new SceneComponent("Network Player", "Network", component),
            RigidbodyComponent => new SceneComponent("Rigidbody", "Physics", component),
            BoxColliderComponent => new SceneComponent("Box Collider", "Physics", component),
            SphereColliderComponent => new SceneComponent("Sphere Collider", "Physics", component),
            CapsuleColliderComponent => new SceneComponent("Capsule Collider", "Physics", component),
            Rigidbody2DComponent => new SceneComponent("Rigidbody 2D", "Physics 2D", component),
            BoxCollider2DComponent => new SceneComponent("Box Collider 2D", "Physics 2D", component),
            CircleCollider2DComponent => new SceneComponent("Circle Collider 2D", "Physics 2D", component),
            AudioSourceComponent => new SceneComponent("Audio Source", "Audio", component),
            AudioListenerComponent => new SceneComponent("Audio Listener", "Audio", component),
            PostProcessingComponent => new SceneComponent("Post Processing", "Object", component),
            ScreenGuiComponent => new SceneComponent("ScreenGui", "UI", component),
            GuiElementComponent => new SceneComponent("Gui Element", "UI", component),
            _ => throw new ArgumentException(
                $"Component type {component.GetType().Name} cannot be shown in the editor.",
                nameof(component))
        };
    }
}
