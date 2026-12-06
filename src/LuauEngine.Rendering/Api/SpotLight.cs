using System.Numerics;

namespace LuauEngine.Rendering;

// cone angles arrive pre-converted to cosines; brightness falls off with distance
// and reaches zero at Radius, like a point light
public sealed record SpotLight(
    Vector3 Position,
    Vector3 Direction,
    Vector3 Color,
    float Intensity,
    float Radius,
    float InnerCos,
    float OuterCos);
