using System.Numerics;
using LuauEngine.Assets;

namespace LuauEngine.Rendering;

// MeshKey and TextureKey identify GPU uploads; a new data instance under the same key is uploaded again
public sealed record RenderItem(
    object MeshKey,
    MeshData Mesh,
    Matrix4x4 World,
    Vector4 BaseColor,
    object? TextureKey,
    TextureData? Texture);
