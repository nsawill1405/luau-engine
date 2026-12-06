using LuauEngine.Scene;

namespace LuauEngine.Editor.Core.Models;

public static class ComponentCatalog
{
    public static readonly IReadOnlyList<ComponentDescriptor> All =
    [
        new(
            "mesh",
            "Mesh",
            "Rendering",
            "Renders a 3D mesh with a material",
            typeof(MeshRendererComponent),
            () => new MeshRendererComponent()),
        new(
            "sprite",
            "Sprite",
            "Rendering",
            "Renders a 2D sprite texture",
            typeof(SpriteRendererComponent),
            () => new SpriteRendererComponent()),
        new(
            "tilemap",
            "Tilemap",
            "Rendering",
            "Draws and collides a grid of tileset cells",
            typeof(TilemapComponent),
            () => new TilemapComponent()),
        new(
            "sprite_animator",
            "Sprite Animator",
            "Rendering",
            "Plays a named sprite-sheet animation clip",
            typeof(SpriteAnimatorComponent),
            () => new SpriteAnimatorComponent()),
        new(
            "camera",
            "Camera",
            "Rendering",
            "Renders the scene from this object",
            typeof(CameraComponent),
            () => new CameraComponent()),
        new(
            "light",
            "Light",
            "Rendering",
            "Illuminates objects in the scene",
            typeof(LightComponent),
            () => new LightComponent()),
        new(
            "post_processing",
            "Post Processing",
            "Rendering",
            "Bloom, color grading, vignette, and custom .post effects",
            typeof(PostProcessingComponent),
            () => new PostProcessingComponent()),
        new(
            "script",
            "Luau Script",
            "Scripting",
            "Runs a Luau script on this object",
            typeof(ScriptComponent),
            () => new ScriptComponent()),
        new(
            "rigidbody",
            "Rigidbody",
            "Physics",
            "3D physics body (adds Box Collider if needed)",
            typeof(RigidbodyComponent),
            () => new RigidbodyComponent()),
        new(
            "box_collider",
            "Box Collider",
            "Physics",
            "3D box collision volume",
            typeof(BoxColliderComponent),
            () => new BoxColliderComponent()),
        new(
            "sphere_collider",
            "Sphere Collider",
            "Physics",
            "3D sphere collision volume",
            typeof(SphereColliderComponent),
            () => new SphereColliderComponent()),
        new(
            "capsule_collider",
            "Capsule Collider",
            "Physics",
            "3D capsule collision volume",
            typeof(CapsuleColliderComponent),
            () => new CapsuleColliderComponent()),
        new(
            "rigidbody_2d",
            "Rigidbody 2D",
            "Physics 2D",
            "2D physics body (adds Box Collider 2D if needed)",
            typeof(Rigidbody2DComponent),
            () => new Rigidbody2DComponent()),
        new(
            "box_collider_2d",
            "Box Collider 2D",
            "Physics 2D",
            "2D box collision volume",
            typeof(BoxCollider2DComponent),
            () => new BoxCollider2DComponent()),
        new(
            "circle_collider_2d",
            "Circle Collider 2D",
            "Physics 2D",
            "2D circle collision volume",
            typeof(CircleCollider2DComponent),
            () => new CircleCollider2DComponent()),
        new(
            "audio_source",
            "Audio Source",
            "Audio",
            "Plays audio clips from this object",
            typeof(AudioSourceComponent),
            () => new AudioSourceComponent()),
        new(
            "particle_emitter",
            "Particle Emitter",
            "VFX",
            "Emits glowing billboard particles",
            typeof(ParticleEmitterComponent),
            () => new ParticleEmitterComponent()),
        new(
            "audio_listener",
            "Audio Listener",
            "Audio",
            "Receives 3D spatial audio (one per scene)",
            typeof(AudioListenerComponent),
            () => new AudioListenerComponent()),
        new(
            "network_replication",
            "Network Replication",
            "Network",
            "Replicates this object across connected players",
            typeof(NetworkReplicationComponent),
            () => new NetworkReplicationComponent()),
        new(
            "network_player",
            "Network Player",
            "Network",
            "Marks the player object (adds Replication if needed)",
            typeof(NetworkPlayerComponent),
            () => new NetworkPlayerComponent()),
        new(
            "screen_gui",
            "ScreenGui",
            "UI",
            "2D screen-space UI layer container",
            typeof(ScreenGuiComponent),
            () => new ScreenGuiComponent()),
        new(
            "gui_element",
            "Gui Element",
            "UI",
            "Frame, TextLabel, TextButton, or ProgressBar widget",
            typeof(GuiElementComponent),
            () => new GuiElementComponent())
    ];

    public static ComponentDescriptor? FindById(string id)
    {
        foreach (ComponentDescriptor descriptor in All)
        {
            if (string.Equals(descriptor.Id, id, StringComparison.OrdinalIgnoreCase))
            {
                return descriptor;
            }
        }

        return null;
    }

    public static List<EngineComponent> CreateComponentsToAttach(
        ComponentDescriptor descriptor,
        SceneObject target)
    {
        ArgumentNullException.ThrowIfNull(descriptor);
        ArgumentNullException.ThrowIfNull(target);

        List<EngineComponent> toAttach = new();
        if (descriptor.ComponentType == typeof(RigidbodyComponent) && !HasCollider3D(target))
        {
            toAttach.Add(new BoxColliderComponent());
        }
        else if (descriptor.ComponentType == typeof(Rigidbody2DComponent) && !HasCollider2D(target))
        {
            toAttach.Add(new BoxCollider2DComponent());
        }
        else if (descriptor.ComponentType == typeof(NetworkPlayerComponent) &&
            target.GetComponent<NetworkReplicationComponent>() is null)
        {
            toAttach.Add(new NetworkReplicationComponent());
        }

        toAttach.Add(descriptor.CreateComponent());
        return toAttach;
    }

    public static AddableComponentOption EvaluateOption(
        ComponentDescriptor descriptor,
        SceneObject target,
        SceneDocument document)
    {
        bool alreadyHasExact = target.Components.Any(
            component => component.GetType() == descriptor.ComponentType);
        if (alreadyHasExact)
        {
            return new AddableComponentOption(descriptor, false, "Added");
        }

        bool isPhysics3D = IsPhysics3DType(descriptor.ComponentType);
        bool isPhysics2D = IsPhysics2DType(descriptor.ComponentType);
        if (isPhysics3D && HasPhysics2D(target))
        {
            return new AddableComponentOption(descriptor, false, "Uses 2D physics");
        }

        if (isPhysics2D && HasPhysics3D(target))
        {
            return new AddableComponentOption(descriptor, false, "Uses 3D physics");
        }

        if (typeof(ColliderComponent).IsAssignableFrom(descriptor.ComponentType) && HasCollider3D(target))
        {
            return new AddableComponentOption(descriptor, false, "Has 3D collider");
        }

        if (typeof(Collider2DComponent).IsAssignableFrom(descriptor.ComponentType) && HasCollider2D(target))
        {
            return new AddableComponentOption(descriptor, false, "Has 2D collider");
        }

        if (descriptor.ComponentType == typeof(AudioListenerComponent) &&
            SceneHasComponent<AudioListenerComponent>(document))
        {
            return new AddableComponentOption(descriptor, false, "Scene has listener");
        }

        if (descriptor.ComponentType == typeof(NetworkPlayerComponent) &&
            SceneHasComponent<NetworkPlayerComponent>(document))
        {
            return new AddableComponentOption(descriptor, false, "Scene has player");
        }

        return new AddableComponentOption(descriptor, true, string.Empty);
    }

    private static bool IsPhysics3DType(Type type)
    {
        return type == typeof(RigidbodyComponent) || typeof(ColliderComponent).IsAssignableFrom(type);
    }

    private static bool IsPhysics2DType(Type type)
    {
        return type == typeof(Rigidbody2DComponent) || typeof(Collider2DComponent).IsAssignableFrom(type);
    }

    private static bool HasCollider3D(SceneObject target)
    {
        return target.Components.Any(component => component is ColliderComponent);
    }

    private static bool HasCollider2D(SceneObject target)
    {
        return target.Components.Any(component => component is Collider2DComponent);
    }

    private static bool HasPhysics3D(SceneObject target)
    {
        return target.Components.Any(component => component is ColliderComponent or RigidbodyComponent);
    }

    private static bool HasPhysics2D(SceneObject target)
    {
        return target.Components.Any(component => component is Collider2DComponent or Rigidbody2DComponent);
    }

    private static bool SceneHasComponent<T>(SceneDocument document) where T : EngineComponent
    {
        foreach (SceneObject sceneObject in document.Objects)
        {
            if (sceneObject.GetComponent<T>() is not null)
            {
                return true;
            }
        }

        return false;
    }
}
