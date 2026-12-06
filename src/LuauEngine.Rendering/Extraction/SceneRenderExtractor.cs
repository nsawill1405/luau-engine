using LuauEngine.Assets;
using LuauEngine.Scene;
using Matrix4x4 = System.Numerics.Matrix4x4;
using Quaternion = System.Numerics.Quaternion;
using Vector3 = System.Numerics.Vector3;
using Vector4 = System.Numerics.Vector4;

namespace LuauEngine.Rendering;

// turns a scene document or a running ECS world into a renderer-ready frame request, no GPU involved
public static partial class SceneRenderExtractor
{
    public const float DefaultFieldOfViewDegrees = 60f;
    public const float DefaultNearClip = 0.1f;
    public const float DefaultFarClip = 1000f;

    public static readonly Vector3 DefaultCameraPosition = new(0f, 4f, -8f);

    public static readonly Vector4 DefaultClearColor = new(21f / 255f, 23f / 255f, 27f / 255f, 1f);

    public static RenderCamera ExtractWorldCamera(EcsWorld world, float aspectRatio)
    {
        ArgumentNullException.ThrowIfNull(world);
        if (!float.IsFinite(aspectRatio) || aspectRatio <= 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(aspectRatio), "Aspect ratio must be finite and positive.");
        }

        List<Entity> entities = new(world.Entities);
        entities.Sort((first, second) => first.Id.CompareTo(second.Id));
        Dictionary<Entity, WorldPose> poses = EntityWorldPoses.Compute(world, entities);
        return ExtractCamera(world, entities, poses, aspectRatio);
    }

    // documents go through the same world path as a running game, so both render identically
    public static RenderFrameRequest Extract(
        SceneDocument document,
        AssetDatabase? assets,
        RenderCamera? overrideCamera,
        int width,
        int height,
        bool drawGrid,
        bool drawScreenGui = true,
        double elapsedSeconds = 0.0)
    {
        ArgumentNullException.ThrowIfNull(document);
        EcsWorld world = SceneWorldFactory.CreateUnvalidatedWorld(document);
        return Extract(world, assets, overrideCamera, width, height, drawGrid, drawScreenGui, elapsedSeconds);
    }

    public static RenderFrameRequest Extract(
        EcsWorld world,
        AssetDatabase? assets,
        RenderCamera? overrideCamera,
        int width,
        int height,
        bool drawGrid,
        bool drawScreenGui = true,
        double elapsedSeconds = 0.0)
    {
        ArgumentNullException.ThrowIfNull(world);
        if (width <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(width));
        }

        if (height <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(height));
        }

        List<Entity> entities = new(world.Entities);
        entities.Sort((first, second) => first.Id.CompareTo(second.Id));
        Dictionary<Entity, WorldPose> poses = EntityWorldPoses.Compute(world, entities);
        RenderAssetResolver resolver = new(assets);
        ExtractionContext context = new(world, entities, poses, resolver, new List<string>());
        float aspectRatio = (float)width / height;

        RenderCamera camera = overrideCamera ?? ExtractCamera(context, aspectRatio);
        List<RenderItem> items = ExtractItems(context);
        List<RenderSprite> sprites = ExtractSprites(context);
        sprites.AddRange(ExtractSpriteAnimations(context, elapsedSeconds));
        sprites.AddRange(ExtractTilemaps(context));
        Quaternion billboardRotation = CameraBillboardRotation(camera);
        sprites.AddRange(ParticleExtractor.ExtractParticles(context, billboardRotation, elapsedSeconds));
        RenderLights lights = ExtractLights(context);
        RenderPost? post = ExtractPost(context);
        RenderOverlay overlay = drawScreenGui
            ? ScreenGuiOverlayBuilder.Build(world, width, height)
            : RenderOverlay.Empty;
        return new RenderFrameRequest(camera, DefaultClearColor, items, sprites, lights, drawGrid, context.Warnings)
        {
            Post = post,
            Overlay = overlay
        };
    }

    // sprites face the camera when their rotation matches it; the view matrix is the
    // inverse of the camera's world rotation, so transposing its rotation part undoes it
    private static Quaternion CameraBillboardRotation(RenderCamera camera)
    {
        Matrix4x4 view = camera.View;
        Matrix4x4 rotation = new(
            view.M11, view.M21, view.M31, 0f,
            view.M12, view.M22, view.M32, 0f,
            view.M13, view.M23, view.M33, 0f,
            0f, 0f, 0f, 1f);
        return Quaternion.CreateFromRotationMatrix(rotation);
    }

    // post effects live on the camera entity; a broken custom effect warns and drops out of the chain
    private static RenderPost? ExtractPost(ExtractionContext context)
    {
        foreach (Entity entity in context.Entities)
        {
            if (!context.World.TryGetComponent(entity, out CameraComponent? _) ||
                !context.World.TryGetComponent(entity, out PostProcessingComponent? component))
            {
                continue;
            }

            RenderPost post = new(
                (float)component.BloomThreshold,
                (float)component.BloomIntensity,
                (float)component.VignetteStrength,
                (float)component.Brightness,
                (float)component.Contrast,
                (float)component.Saturation);
            if (string.IsNullOrWhiteSpace(component.PostEffectAssetId))
            {
                return post.AnythingEnabled ? post : null;
            }

            bool loaded = context.Assets.TryLoad(
                "posteffect",
                component.PostEffectAssetId,
                out AssetId effectId,
                out PostEffectData effect,
                out string problem);
            if (loaded)
            {
                return post with { EffectKey = effectId, Effect = effect };
            }

            context.Warn(context.NameOf(entity), problem, "running without the custom post effect");
            return post.AnythingEnabled ? post : null;
        }

        return null;
    }

    private static RenderCamera ExtractCamera(ExtractionContext context, float aspectRatio)
    {
        return ExtractCamera(context.World, context.Entities, context.Poses, aspectRatio);
    }

    private static RenderCamera ExtractCamera(
        EcsWorld world,
        IReadOnlyList<Entity> entities,
        IReadOnlyDictionary<Entity, WorldPose> poses,
        float aspectRatio)
    {
        foreach (Entity entity in entities)
        {
            if (!world.TryGetComponent(entity, out CameraComponent? camera))
            {
                continue;
            }

            WorldPose pose = poses[entity];
            Quaternion rotation = Quaternion.Normalize(pose.Rotation);
            if (camera.Projection == CameraProjection.Orthographic)
            {
                float viewHeight = (float)(camera.OrthographicSize * 2.0);
                return RenderCamera.Orthographic(
                    pose.Position,
                    rotation,
                    viewHeight,
                    aspectRatio,
                    (float)camera.NearClip,
                    (float)camera.FarClip);
            }

            return RenderCamera.Perspective(
                pose.Position,
                rotation,
                (float)camera.FieldOfViewDegrees,
                aspectRatio,
                (float)camera.NearClip,
                (float)camera.FarClip);
        }

        return RenderCamera.LookAt(
            DefaultCameraPosition,
            Vector3.Zero,
            DefaultFieldOfViewDegrees,
            aspectRatio,
            DefaultNearClip,
            DefaultFarClip);
    }
}
