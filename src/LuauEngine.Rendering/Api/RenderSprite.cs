using System.Numerics;
using LuauEngine.Assets;

namespace LuauEngine.Rendering;

// the quad spans SizeWorldUnits in its local XY plane, centered on the origin, facing -Z
public sealed record RenderSprite(
    object TextureKey,
    TextureData Texture,
    Matrix4x4 World,
    int SortingOrder,
    Vector2 SizeWorldUnits);
