using System.Numerics;
using LuauEngine.Assets;

namespace LuauEngine.Rendering;

// the quad spans SizeWorldUnits in its local XY plane, centered on the origin, facing -Z
public sealed record RenderSprite(
    object TextureKey,
    TextureData Texture,
    Matrix4x4 World,
    int SortingOrder,
    Vector2 SizeWorldUnits)
{
    // multiplied into the texture in the sprite shader; particles use it for color and fade
    public Vector4 Tint { get; init; } = Vector4.One;

    // normalized uv rect in bottom-left texture space; the default uses the whole image
    public Vector4 SourceRect { get; init; } = new(0f, 0f, 1f, 1f);
}
