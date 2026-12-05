using System.Numerics;

namespace LuauEngine.Rendering;

// ground grid on the XZ plane at y = 0, one line per world unit, with the X and Z axes tinted
internal static class GridLines
{
    public const int FloatsPerVertex = 7;

    private const int HalfExtent = 20;

    private static readonly Vector4 LineColor = new(0.36f, 0.39f, 0.44f, 0.55f);
    private static readonly Vector4 XAxisColor = new(0.97f, 0.32f, 0.29f, 0.9f);
    private static readonly Vector4 ZAxisColor = new(0.35f, 0.65f, 1f, 0.9f);

    public static float[] Build()
    {
        List<float> vertices = new();
        for (int offset = -HalfExtent; offset <= HalfExtent; offset++)
        {
            bool isAxis = offset == 0;
            Vector4 lineAlongX = isAxis ? XAxisColor : LineColor;
            Vector4 lineAlongZ = isAxis ? ZAxisColor : LineColor;
            AddLine(vertices, new Vector3(-HalfExtent, 0f, offset), new Vector3(HalfExtent, 0f, offset), lineAlongX);
            AddLine(vertices, new Vector3(offset, 0f, -HalfExtent), new Vector3(offset, 0f, HalfExtent), lineAlongZ);
        }

        return vertices.ToArray();
    }

    private static void AddLine(List<float> vertices, Vector3 start, Vector3 end, Vector4 color)
    {
        AddVertex(vertices, start, color);
        AddVertex(vertices, end, color);
    }

    private static void AddVertex(List<float> vertices, Vector3 position, Vector4 color)
    {
        vertices.Add(position.X);
        vertices.Add(position.Y);
        vertices.Add(position.Z);
        vertices.Add(color.X);
        vertices.Add(color.Y);
        vertices.Add(color.Z);
        vertices.Add(color.W);
    }
}
