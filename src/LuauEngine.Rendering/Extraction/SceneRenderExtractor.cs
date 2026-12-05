using LuauEngine.Assets;
using LuauEngine.Scene;
using Quaternion = System.Numerics.Quaternion;
using Vector3 = System.Numerics.Vector3;
using Vector4 = System.Numerics.Vector4;

namespace LuauEngine.Rendering;

// turns a scene document into a renderer-ready frame request, no GPU involved
public static partial class SceneRenderExtractor
{
    public const float DefaultFieldOfViewDegrees = 60f;
    public const float DefaultNearClip = 0.1f;
    public const float DefaultFarClip = 1000f;

    public static readonly Vector3 DefaultCameraPosition = new(0f, 4f, -8f);

    public static readonly Vector4 DefaultClearColor = new(21f / 255f, 23f / 255f, 27f / 255f, 1f);

    public static RenderFrameRequest Extract(
        SceneDocument document,
        AssetDatabase? assets,
        RenderCamera? overrideCamera,
        int width,
        int height,
        bool drawGrid)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (width <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(width));
        }

        if (height <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(height));
        }

        Dictionary<SceneObjectId, WorldPose> poses = SceneWorldPoses.Compute(document);
        RenderAssetResolver resolver = new(assets);
        ExtractionContext context = new(document, poses, resolver, new List<string>());
        float aspectRatio = (float)width / height;

        RenderCamera camera = overrideCamera ?? ExtractCamera(document, poses, aspectRatio);
        List<RenderItem> items = ExtractItems(context);
        List<RenderSprite> sprites = ExtractSprites(context);
        RenderLights lights = ExtractLights(context);
        return new RenderFrameRequest(camera, DefaultClearColor, items, sprites, lights, drawGrid, context.Warnings);
    }

    private static RenderCamera ExtractCamera(
        SceneDocument document,
        Dictionary<SceneObjectId, WorldPose> poses,
        float aspectRatio)
    {
        foreach (SceneObject sceneObject in document.Objects)
        {
            CameraComponent? camera = sceneObject.GetComponent<CameraComponent>();
            if (camera is null)
            {
                continue;
            }

            WorldPose pose = poses[sceneObject.Id];
            Quaternion rotation = Quaternion.Normalize(pose.Rotation);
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
