using System.Numerics;

namespace LuauEngine.Rendering;

public sealed record RenderLights(
    Vector3 AmbientColor,
    DirectionalLight? Sun,
    IReadOnlyList<PointLight> Points,
    IReadOnlyList<SpotLight> Spots)
{
    public const int MaxPointLights = 4;

    public const int MaxSpotLights = 4;

    public RenderLights(Vector3 ambientColor, DirectionalLight? sun, IReadOnlyList<PointLight> points)
        : this(ambientColor, sun, points, Array.Empty<SpotLight>())
    {
    }
}
