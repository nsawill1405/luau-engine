using System.Numerics;

namespace LuauEngine.Rendering;

// brightness falls off as Intensity / distance squared and reaches zero at Radius
public sealed record PointLight(Vector3 Position, Vector3 Color, float Intensity, float Radius);
