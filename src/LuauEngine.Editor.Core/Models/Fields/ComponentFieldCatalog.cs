using LuauEngine.Assets;
using LuauEngine.Scene;

namespace LuauEngine.Editor.Core.Models;

// hand-written field lists per component type; the transform keeps its own inspector editor and lists none
public static partial class ComponentFieldCatalog
{
    private const double MaximumFieldOfViewDegrees = 180.0;
    private const double MaximumAudioLevel = 4.0;
    private const long MaximumAudioPriority = 255;

    public static IReadOnlyList<ComponentField> For(EngineComponent component)
    {
        ArgumentNullException.ThrowIfNull(component);

        return component switch
        {
            TransformComponent => Array.Empty<ComponentField>(),
            CameraComponent camera => CameraFields(camera),
            LightComponent light => LightFields(light),
            ParticleEmitterComponent particleEmitter => ParticleEmitterFields(particleEmitter),
            MeshRendererComponent mesh => MeshRendererFields(mesh),
            SpriteRendererComponent sprite => SpriteRendererFields(sprite),
            TilemapComponent tilemap => TilemapFields(tilemap),
            SpriteAnimatorComponent spriteAnimator => SpriteAnimatorFields(spriteAnimator),
            ScriptComponent script => ScriptFields(script),
            NetworkReplicationComponent replication => NetworkReplicationFields(replication),
            NetworkPlayerComponent => Array.Empty<ComponentField>(),
            RigidbodyComponent rigidbody => RigidbodyFields(rigidbody),
            ColliderComponent collider => ColliderFields(collider),
            Rigidbody2DComponent rigidbody2D => Rigidbody2DFields(rigidbody2D),
            Collider2DComponent collider2D => Collider2DFields(collider2D),
            AudioSourceComponent audioSource => AudioSourceFields(audioSource),
            AudioListenerComponent => Array.Empty<ComponentField>(),
            PostProcessingComponent postProcessing => PostProcessingFields(postProcessing),
            ScreenGuiComponent screenGui => ScreenGuiFields(screenGui),
            GuiElementComponent guiElement => GuiElementFields(guiElement),
            _ => throw new ArgumentException(
                $"Component type {component.GetType().Name} has no inspector fields.",
                nameof(component))
        };
    }

    private static List<ComponentField> CameraFields(CameraComponent camera)
    {
        return new List<ComponentField>
        {
            ComponentField.Enum(
                nameof(CameraComponent.Projection),
                "Projection",
                () => camera.Projection,
                value => camera.Projection = value),
            ComponentField.Number(
                nameof(CameraComponent.FieldOfViewDegrees),
                "Field of view",
                () => camera.FieldOfViewDegrees,
                value => camera.FieldOfViewDegrees = value,
                minimum: 0.0,
                maximum: MaximumFieldOfViewDegrees),
            ComponentField.Number(
                nameof(CameraComponent.NearClip),
                "Near clip",
                () => camera.NearClip,
                value => camera.NearClip = value,
                minimum: 0.0),
            ComponentField.Number(
                nameof(CameraComponent.FarClip),
                "Far clip",
                () => camera.FarClip,
                value => camera.FarClip = value,
                minimum: 0.0),
            ComponentField.Number(
                nameof(CameraComponent.OrthographicSize),
                "Ortho size",
                () => camera.OrthographicSize,
                value => camera.OrthographicSize = value,
                minimum: 0.0)
        };
    }

    private static List<ComponentField> LightFields(LightComponent light)
    {
        return new List<ComponentField>
        {
            ComponentField.Enum(nameof(LightComponent.Kind), "Kind", () => light.Kind, value => light.Kind = value),
            ComponentField.Color(
                nameof(LightComponent.Color),
                "Color",
                () => light.Color,
                value => light.Color = value),
            ComponentField.Number(
                nameof(LightComponent.Intensity),
                "Intensity",
                () => light.Intensity,
                value => light.Intensity = value,
                minimum: 0.0),
            ComponentField.Number(
                nameof(LightComponent.InnerConeAngleDegrees),
                "Inner Cone (deg)",
                () => light.InnerConeAngleDegrees,
                value => light.InnerConeAngleDegrees = value,
                minimum: 0.0,
                maximum: 90.0),
            ComponentField.Number(
                nameof(LightComponent.OuterConeAngleDegrees),
                "Outer Cone (deg)",
                () => light.OuterConeAngleDegrees,
                value => light.OuterConeAngleDegrees = value,
                minimum: 0.0,
                maximum: 90.0)
        };
    }

    private static List<ComponentField> PostProcessingFields(PostProcessingComponent postProcessing)
    {
        return new List<ComponentField>
        {
            ComponentField.Number(
                nameof(PostProcessingComponent.BloomThreshold),
                "Bloom threshold",
                () => postProcessing.BloomThreshold,
                value => postProcessing.BloomThreshold = value,
                minimum: 0.0),
            ComponentField.Number(
                nameof(PostProcessingComponent.BloomIntensity),
                "Bloom intensity",
                () => postProcessing.BloomIntensity,
                value => postProcessing.BloomIntensity = value,
                minimum: 0.0),
            ComponentField.Number(
                nameof(PostProcessingComponent.VignetteStrength),
                "Vignette strength",
                () => postProcessing.VignetteStrength,
                value => postProcessing.VignetteStrength = value,
                minimum: 0.0,
                maximum: 1.0),
            ComponentField.Number(
                nameof(PostProcessingComponent.Brightness),
                "Brightness",
                () => postProcessing.Brightness,
                value => postProcessing.Brightness = value),
            ComponentField.Number(
                nameof(PostProcessingComponent.Contrast),
                "Contrast",
                () => postProcessing.Contrast,
                value => postProcessing.Contrast = value,
                minimum: 0.0),
            ComponentField.Number(
                nameof(PostProcessingComponent.Saturation),
                "Saturation",
                () => postProcessing.Saturation,
                value => postProcessing.Saturation = value,
                minimum: 0.0),
            ComponentField.AssetReference(
                nameof(PostProcessingComponent.PostEffectAssetId),
                "Post effect",
                AssetType.PostEffect,
                () => postProcessing.PostEffectAssetId,
                value => postProcessing.PostEffectAssetId = value)
        };
    }

    private static List<ComponentField> MeshRendererFields(MeshRendererComponent mesh)
    {
        return new List<ComponentField>
        {
            ComponentField.AssetReference(
                nameof(MeshRendererComponent.MeshAssetId),
                "Mesh",
                AssetType.Mesh,
                () => mesh.MeshAssetId,
                value => mesh.MeshAssetId = value),
            ComponentField.AssetReference(
                nameof(MeshRendererComponent.MaterialAssetId),
                "Material",
                AssetType.Material,
                () => mesh.MaterialAssetId,
                value => mesh.MaterialAssetId = value)
        };
    }

    private static List<ComponentField> SpriteRendererFields(SpriteRendererComponent sprite)
    {
        return new List<ComponentField>
        {
            ComponentField.AssetReference(
                nameof(SpriteRendererComponent.SpriteAssetId),
                "Sprite",
                AssetType.Texture,
                () => sprite.SpriteAssetId,
                value => sprite.SpriteAssetId = value),
            ComponentField.Integer(
                nameof(SpriteRendererComponent.SortingOrder),
                "Sorting order",
                () => sprite.SortingOrder,
                value => sprite.SortingOrder = (int)value,
                int.MinValue,
                int.MaxValue)
        };
    }



    private static List<ComponentField> SpriteAnimatorFields(SpriteAnimatorComponent animator)
    {
        return new List<ComponentField>
        {
            ComponentField.AssetReference(
                nameof(SpriteAnimatorComponent.AnimationAssetId),
                "Animation",
                AssetType.SpriteAnimation,
                () => animator.AnimationAssetId,
                value => animator.AnimationAssetId = value),
            ComponentField.Text(
                nameof(SpriteAnimatorComponent.InitialClip),
                "Initial clip",
                () => animator.InitialClip,
                value => animator.InitialClip = value),
            ComponentField.Boolean(
                nameof(SpriteAnimatorComponent.AutoPlay),
                "Auto play",
                () => animator.AutoPlay,
                value => animator.AutoPlay = value),
            ComponentField.Number(
                nameof(SpriteAnimatorComponent.Speed),
                "Speed",
                () => animator.Speed,
                value => animator.Speed = value,
                minimum: 0.0),
            ComponentField.Integer(
                nameof(SpriteAnimatorComponent.SortingOrder),
                "Sorting order",
                () => animator.SortingOrder,
                value => animator.SortingOrder = (int)value,
                int.MinValue,
                int.MaxValue)
        };
    }

    private static List<ComponentField> TilemapFields(TilemapComponent tilemap)
    {
        return new List<ComponentField>
        {
            ComponentField.AssetReference(
                nameof(TilemapComponent.TilesetAssetId),
                "Tileset",
                AssetType.Tileset,
                () => tilemap.TilesetAssetId,
                value => tilemap.TilesetAssetId = value),
            ComponentField.Integer(
                nameof(TilemapComponent.Width),
                "Width",
                () => tilemap.Width,
                value => tilemap.Resize((int)value, tilemap.Height),
                1,
                512),
            ComponentField.Integer(
                nameof(TilemapComponent.Height),
                "Height",
                () => tilemap.Height,
                value => tilemap.Resize(tilemap.Width, (int)value),
                1,
                512),
            ComponentField.Number(
                nameof(TilemapComponent.CellSize),
                "Cell size",
                () => tilemap.CellSize,
                value => tilemap.CellSize = value,
                minimum: 0.0),
            ComponentField.Integer(
                nameof(TilemapComponent.SortingOrder),
                "Sorting order",
                () => tilemap.SortingOrder,
                value => tilemap.SortingOrder = (int)value,
                int.MinValue,
                int.MaxValue),
            ComponentField.Boolean(
                nameof(TilemapComponent.CollisionEnabled),
                "Collision",
                () => tilemap.CollisionEnabled,
                value => tilemap.CollisionEnabled = value),
            ComponentField.Integer(
                nameof(TilemapComponent.CollisionLayer),
                "Collision layer",
                () => tilemap.CollisionLayer,
                value => tilemap.CollisionLayer = (int)value,
                0,
                31),
            ComponentField.LayerMask(
                nameof(TilemapComponent.CollisionMask),
                "Collides with",
                () => tilemap.CollisionMask,
                value => tilemap.CollisionMask = value)
        };
    }

    private static List<ComponentField> ScriptFields(ScriptComponent script)
    {
        return new List<ComponentField>
        {
            ComponentField.AssetReference(
                nameof(ScriptComponent.ScriptAssetId),
                "Script",
                AssetType.Script,
                () => script.ScriptAssetId,
                value => script.ScriptAssetId = value),
            ComponentField.Enum(
                nameof(ScriptComponent.RunOn),
                "Run on",
                () => script.RunOn,
                value => script.RunOn = value)
        };
    }

    private static List<ComponentField> NetworkReplicationFields(NetworkReplicationComponent replication)
    {
        return new List<ComponentField>
        {
            ComponentField.Boolean(
                nameof(NetworkReplicationComponent.ReplicateTransform),
                "Replicate transform",
                () => replication.ReplicateTransform,
                value => replication.ReplicateTransform = value),
            ComponentField.Boolean(
                nameof(NetworkReplicationComponent.AssignToJoiningPeer),
                "Assign to joiner",
                () => replication.AssignToJoiningPeer,
                value => replication.AssignToJoiningPeer = value),
            ComponentField.Enum(
                nameof(NetworkReplicationComponent.Authority),
                "Authority",
                () => replication.Authority,
                value => replication.Authority = value),
            ComponentField.Number(
                nameof(NetworkReplicationComponent.MaxOwnerSpeed),
                "Max owner speed",
                () => replication.MaxOwnerSpeed,
                value => replication.MaxOwnerSpeed = value)
        };
    }

    private static List<ComponentField> AudioSourceFields(AudioSourceComponent source)
    {
        return new List<ComponentField>
        {
            ComponentField.AssetReference(
                nameof(AudioSourceComponent.ClipAssetId),
                "Clip",
                AssetType.Audio,
                () => source.ClipAssetId,
                value => source.ClipAssetId = value),
            ComponentField.Number(
                nameof(AudioSourceComponent.Volume),
                "Volume",
                () => source.Volume,
                value => source.Volume = value,
                minimum: 0.0,
                maximum: MaximumAudioLevel),
            ComponentField.Number(
                nameof(AudioSourceComponent.Pitch),
                "Pitch",
                () => source.Pitch,
                value => source.Pitch = value,
                minimum: 0.0,
                maximum: MaximumAudioLevel),
            ComponentField.Boolean(
                nameof(AudioSourceComponent.Loop),
                "Loop",
                () => source.Loop,
                value => source.Loop = value),
            ComponentField.Boolean(
                nameof(AudioSourceComponent.PlayOnStart),
                "Play on start",
                () => source.PlayOnStart,
                value => source.PlayOnStart = value),
            ComponentField.Boolean(
                nameof(AudioSourceComponent.Spatial),
                "Spatial",
                () => source.Spatial,
                value => source.Spatial = value),
            ComponentField.Number(
                nameof(AudioSourceComponent.MinDistance),
                "Min distance",
                () => source.MinDistance,
                value => source.MinDistance = value,
                minimum: 0.0),
            ComponentField.Number(
                nameof(AudioSourceComponent.MaxDistance),
                "Max distance",
                () => source.MaxDistance,
                value => source.MaxDistance = value,
                minimum: 0.0),
            ComponentField.Integer(
                nameof(AudioSourceComponent.Priority),
                "Priority",
                () => source.Priority,
                value => source.Priority = (int)value,
                0,
                MaximumAudioPriority)
        };
    }
}
