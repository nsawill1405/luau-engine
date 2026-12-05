using System.Numerics;

namespace LuauEngine.Rendering;

public sealed record RenderLights(Vector3 AmbientColor, DirectionalLight? Sun, IReadOnlyList<PointLight> Points)
{
    public const int MaxPointLights = 4;
}
