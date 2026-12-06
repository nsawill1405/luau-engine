using System.Numerics;
using System.Runtime.InteropServices;

namespace LuauEngine.Rendering;

// mirrors the DrawUniforms block in the shaders, std140 layout
[StructLayout(LayoutKind.Sequential)]
internal struct DrawUniforms
{
    public const uint SizeInBytes = 816;

    public Matrix4x4 View;
    public Matrix4x4 Projection;
    public Matrix4x4 World;
    public Matrix4x4 NormalMatrix;
    public Vector4 BaseColor;
    public Vector4 CameraPosition;
    public Vector4 AmbientColor;
    public Vector4 SunDirection;
    public Vector4 SunColor;
    public PointLightArray PointPositions;
    public PointLightArray PointColors;
    public Vector4 LightCounts;
    public Matrix4x4 LightView;
    public Matrix4x4 LightProjection;
    public SpotLightArray SpotPositions;
    public SpotLightArray SpotDirections;
    public SpotLightArray SpotColors;
    public Vector4 TextureRect;
}
