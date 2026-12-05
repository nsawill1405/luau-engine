using LuauEngine.Assets;
using LuauEngine.Scene;
using Matrix4x4 = System.Numerics.Matrix4x4;
using Vector2 = System.Numerics.Vector2;
using Vector3 = System.Numerics.Vector3;
using Vector4 = System.Numerics.Vector4;

namespace LuauEngine.Rendering;

public static partial class SceneRenderExtractor
{
    public const float SpritePixelsPerWorldUnit = 100f;

    public static readonly Vector4 DefaultBaseColor = new(184f / 255f, 190f / 255f, 198f / 255f, 1f);

    public static readonly object MissingSpriteKey = new();

    public static readonly TextureData MissingSpriteTexture = new(1, 1, new byte[] { 255, 0, 255, 255 });

    private const string MeshKind = "mesh";
    private const string MaterialKind = "material";
    private const string TextureKind = "texture";
    private const string SpriteKind = "sprite";

    private static List<RenderItem> ExtractItems(ExtractionContext context)
    {
        List<RenderItem> items = new();
        foreach (SceneObject sceneObject in context.Document.Objects)
        {
            MeshRendererComponent? renderer = sceneObject.GetComponent<MeshRendererComponent>();
            if (renderer is null)
            {
                continue;
            }

            if (!IsDrawable(context, sceneObject))
            {
                continue;
            }

            RenderItem item = ExtractItem(context, sceneObject, renderer);
            items.Add(item);
        }

        return items;
    }

    private static RenderItem ExtractItem(
        ExtractionContext context,
        SceneObject sceneObject,
        MeshRendererComponent renderer)
    {
        object meshKey = BuiltInMeshes.CubeKey;
        MeshData mesh = BuiltInMeshes.Cube;
        bool meshLoaded = context.Assets.TryLoad(
            MeshKind,
            renderer.MeshAssetId,
            out AssetId meshId,
            out MeshData loadedMesh,
            out string meshProblem);
        if (meshLoaded)
        {
            meshKey = meshId;
            mesh = loadedMesh;
        }
        else
        {
            context.Warn(sceneObject.Name, meshProblem, "drawing the built-in cube");
        }

        MaterialChoice material = ResolveMaterial(context, sceneObject.Name, renderer.MaterialAssetId);
        WorldPose pose = context.Poses[sceneObject.Id];
        return new RenderItem(meshKey, mesh, pose.World, material.BaseColor, material.TextureKey, material.Texture);
    }

    private static MaterialChoice ResolveMaterial(ExtractionContext context, string objectName, string materialIdText)
    {
        MaterialChoice fallback = new(DefaultBaseColor, null, null);
        if (string.IsNullOrWhiteSpace(materialIdText))
        {
            return fallback;
        }

        bool materialLoaded = context.Assets.TryLoad(
            MaterialKind,
            materialIdText,
            out AssetId _,
            out MaterialData material,
            out string materialProblem);
        if (!materialLoaded)
        {
            context.Warn(objectName, materialProblem, "using the default grey");
            return fallback;
        }

        Vector4 baseColor = DefaultBaseColor;
        if (HexColor.TryParse(material.BaseColor, out Vector3 parsedColor))
        {
            baseColor = new Vector4(parsedColor, 1f);
        }
        else
        {
            string problem = "has an invalid base color '" + material.BaseColor + "'";
            context.Warn(objectName, problem, "using the default grey");
        }

        if (material.BaseTexture is not AssetId textureId)
        {
            return new MaterialChoice(baseColor, null, null);
        }

        bool textureLoaded = context.Assets.TryLoad(
            TextureKind,
            textureId,
            out TextureData texture,
            out string textureProblem);
        if (!textureLoaded)
        {
            context.Warn(objectName, textureProblem, "drawing without a texture");
            return new MaterialChoice(baseColor, null, null);
        }

        return new MaterialChoice(baseColor, textureId, texture);
    }

    private static List<RenderSprite> ExtractSprites(ExtractionContext context)
    {
        List<RenderSprite> sprites = new();
        foreach (SceneObject sceneObject in context.Document.Objects)
        {
            SpriteRendererComponent? renderer = sceneObject.GetComponent<SpriteRendererComponent>();
            if (renderer is null)
            {
                continue;
            }

            if (!IsDrawable(context, sceneObject))
            {
                continue;
            }

            object textureKey = MissingSpriteKey;
            TextureData texture = MissingSpriteTexture;
            bool loaded = context.Assets.TryLoad(
                SpriteKind,
                renderer.SpriteAssetId,
                out AssetId spriteId,
                out TextureData loadedTexture,
                out string problem);
            if (loaded)
            {
                textureKey = spriteId;
                texture = loadedTexture;
            }
            else
            {
                context.Warn(sceneObject.Name, problem, "drawing the magenta placeholder");
            }

            Vector2 size = new(texture.Width / SpritePixelsPerWorldUnit, texture.Height / SpritePixelsPerWorldUnit);
            WorldPose pose = context.Poses[sceneObject.Id];
            sprites.Add(new RenderSprite(textureKey, texture, pose.World, renderer.SortingOrder, size));
        }

        return sprites;
    }

    // a zero scale anywhere up the chain collapses the object and leaves no normal matrix to light it with
    private static bool IsDrawable(ExtractionContext context, SceneObject sceneObject)
    {
        WorldPose pose = context.Poses[sceneObject.Id];
        bool isInvertible = Matrix4x4.Invert(pose.World, out Matrix4x4 _);
        if (!isInvertible)
        {
            context.Warn(sceneObject.Name, "has a zero scale", "it is not drawn");
        }

        return isInvertible;
    }

    private sealed record MaterialChoice(Vector4 BaseColor, object? TextureKey, TextureData? Texture);
}
