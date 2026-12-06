using LuauEngine.Scene;
using Vector3 = System.Numerics.Vector3;

namespace LuauEngine.Rendering;

public static partial class SceneRenderExtractor
{
    public const float AmbientLevel = 0.35f;

    // a point light reaches as far as Intensity / distance^2 stays above this, so radius = sqrt(Intensity / cutoff)
    public const float PointLightCutoff = 0.01f;

    private static List<RenderLightCandidate> CollectLights(ExtractionContext context)
    {
        List<RenderLightCandidate> lights = new();
        foreach (Entity entity in context.Entities)
        {
            if (!context.World.TryGetComponent(entity, out LightComponent? light))
            {
                continue;
            }

            string objectName = context.NameOf(entity);

            Vector3 color = Vector3.One;
            if (HexColor.TryParse(light.Color, out Vector3 parsedColor))
            {
                color = parsedColor;
            }
            else
            {
                context.Warn(objectName, "has an invalid light color '" + light.Color + "'", "using white");
            }

            WorldPose pose = context.Poses[entity];
            lights.Add(new RenderLightCandidate(
                objectName,
                light.Kind,
                pose,
                color,
                (float)light.Intensity,
                (float)light.InnerConeAngleDegrees,
                (float)light.OuterConeAngleDegrees));
        }

        return lights;
    }

    private static RenderLights ExtractLights(ExtractionContext context)
    {
        DirectionalLight? sun = null;
        List<PointLight> points = new();
        List<SpotLight> spots = new();
        foreach (RenderLightCandidate light in CollectLights(context))
        {
            if (light.Kind == LightKind.Directional)
            {
                if (sun is not null)
                {
                    context.Warn(light.ObjectName, "is an extra directional light", "only the first one is used");
                    continue;
                }

                Vector3 direction = RenderCamera.ForwardOf(light.Pose.Rotation);
                sun = new DirectionalLight(Vector3.Normalize(direction), light.Color, light.Intensity);
                continue;
            }

            if (light.Kind == LightKind.Spot)
            {
                if (spots.Count == RenderLights.MaxSpotLights)
                {
                    context.Warn(
                        light.ObjectName,
                        "is past the " + RenderLights.MaxSpotLights + " spot light limit",
                        "it is skipped");
                    continue;
                }

                Vector3 spotDirection = RenderCamera.ForwardOf(light.Pose.Rotation);
                float spotRadius = PointLightRadius(light.Intensity);
                float innerCos = MathF.Cos(light.InnerConeAngleDegrees * MathF.PI / 180f);
                float outerCos = MathF.Cos(light.OuterConeAngleDegrees * MathF.PI / 180f);
                spots.Add(new SpotLight(
                    light.Pose.Position,
                    Vector3.Normalize(spotDirection),
                    light.Color,
                    light.Intensity,
                    spotRadius,
                    innerCos,
                    outerCos));
                continue;
            }

            if (points.Count == RenderLights.MaxPointLights)
            {
                context.Warn(
                    light.ObjectName,
                    "is past the " + RenderLights.MaxPointLights + " point light limit",
                    "it is skipped");
                continue;
            }

            float radius = PointLightRadius(light.Intensity);
            points.Add(new PointLight(light.Pose.Position, light.Color, light.Intensity, radius));
        }

        Vector3 ambient = new(AmbientLevel, AmbientLevel, AmbientLevel);
        return new RenderLights(ambient, sun, points, spots);
    }

    public static float PointLightRadius(float intensity)
    {
        float clampedIntensity = Math.Max(intensity, 0f);
        return MathF.Sqrt(clampedIntensity / PointLightCutoff);
    }

    private sealed record RenderLightCandidate(
        string ObjectName,
        LightKind Kind,
        WorldPose Pose,
        Vector3 Color,
        float Intensity,
        float InnerConeAngleDegrees,
        float OuterConeAngleDegrees);
}
