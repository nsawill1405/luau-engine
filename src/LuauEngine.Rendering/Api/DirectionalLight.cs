using System.Numerics;

namespace LuauEngine.Rendering;

// Direction is the way the light travels, so a surface facing -Direction is fully lit
public sealed record DirectionalLight(Vector3 Direction, Vector3 Color, float Intensity);
