using System.Numerics;
using LuauEngine.Assets;

namespace LuauEngine.Rendering;

// procedural unit primitives: sphere, cylinder, capsule and plane, plus the id resolution
// shared by the renderer and the inspector picker
public static partial class BuiltInMeshes
{
    public const string CubeId = "builtin:cube";
    public const string SphereId = "builtin:sphere";
    public const string CylinderId = "builtin:cylinder";
    public const string CapsuleId = "builtin:capsule";
    public const string PlaneId = "builtin:plane";

    public static readonly object SphereKey = new BuiltInMeshKey("sphere");
    public static readonly object CylinderKey = new BuiltInMeshKey("cylinder");
    public static readonly object CapsuleKey = new BuiltInMeshKey("capsule");
    public static readonly object PlaneKey = new BuiltInMeshKey("plane");

    public static readonly MeshData Sphere = BuildUvSphere(0.5f, 16, 12);
    public static readonly MeshData Cylinder = BuildCylinder(0.5f, 1.0f, 16);
    public static readonly MeshData Capsule = BuildCapsule(0.35f, 1.4f, 16, 6);
    public static readonly MeshData Plane = BuildPlane();

    public static readonly IReadOnlyList<(string Id, string Label)> PrimitiveIds = new List<(string, string)>
    {
        (CubeId, "Built-in: Cube"),
        (SphereId, "Built-in: Sphere"),
        (CylinderId, "Built-in: Cylinder"),
        (CapsuleId, "Built-in: Capsule"),
        (PlaneId, "Built-in: Plane")
    };

    public static bool TryResolve(string? id, out object key, out MeshData mesh)
    {
        string normalized = id?.Trim() ?? string.Empty;
        if (string.Equals(normalized, CubeId, StringComparison.OrdinalIgnoreCase))
        {
            key = CubeKey;
            mesh = Cube;
            return true;
        }

        if (string.Equals(normalized, SphereId, StringComparison.OrdinalIgnoreCase))
        {
            key = SphereKey;
            mesh = Sphere;
            return true;
        }

        if (string.Equals(normalized, CylinderId, StringComparison.OrdinalIgnoreCase))
        {
            key = CylinderKey;
            mesh = Cylinder;
            return true;
        }

        if (string.Equals(normalized, CapsuleId, StringComparison.OrdinalIgnoreCase))
        {
            key = CapsuleKey;
            mesh = Capsule;
            return true;
        }

        if (string.Equals(normalized, PlaneId, StringComparison.OrdinalIgnoreCase))
        {
            key = PlaneKey;
            mesh = Plane;
            return true;
        }

        key = CubeKey;
        mesh = Cube;
        return false;
    }

    private static MeshData BuildPlane()
    {
        var positions = new List<float>();
        var normals = new List<float>();
        var texCoords = new List<float>();
        var indices = new List<uint>();
        Vector3 normal = Vector3.UnitY;
        AddQuadVertex(positions, normals, texCoords, new Vector3(-0.5f, 0f, -0.5f), normal, 0f, 1f);
        AddQuadVertex(positions, normals, texCoords, new Vector3(0.5f, 0f, -0.5f), normal, 1f, 1f);
        AddQuadVertex(positions, normals, texCoords, new Vector3(0.5f, 0f, 0.5f), normal, 1f, 0f);
        AddQuadVertex(positions, normals, texCoords, new Vector3(-0.5f, 0f, 0.5f), normal, 0f, 0f);
        indices.AddRange(new uint[] { 0, 2, 1, 0, 3, 2 });
        return new MeshData(positions.ToArray(), normals.ToArray(), texCoords.ToArray(), indices.ToArray());
    }

    private static MeshData BuildUvSphere(float radius, int segments, int rings)
    {
        var positions = new List<float>();
        var normals = new List<float>();
        var texCoords = new List<float>();
        var indices = new List<uint>();
        for (int ring = 0; ring <= rings; ring++)
        {
            float phi = MathF.PI * ring / rings;
            float sinPhi = MathF.Sin(phi);
            float cosPhi = MathF.Cos(phi);
            for (int segment = 0; segment <= segments; segment++)
            {
                float theta = 2f * MathF.PI * segment / segments;
                Vector3 normal = new(sinPhi * MathF.Cos(theta), cosPhi, sinPhi * MathF.Sin(theta));
                Vector3 position = normal * radius;
                positions.AddRange(new[] { position.X, position.Y, position.Z });
                normals.AddRange(new[] { normal.X, normal.Y, normal.Z });
                texCoords.AddRange(new[] { (float)segment / segments, 1f - (float)ring / rings });
            }
        }

        for (int ring = 0; ring < rings; ring++)
        {
            for (int segment = 0; segment < segments; segment++)
            {
                uint a = (uint)(ring * (segments + 1) + segment);
                uint b = a + 1;
                uint c = a + (uint)(segments + 1);
                uint d = c + 1;
                indices.AddRange(new[] { a, c, b, b, c, d });
            }
        }

        return new MeshData(positions.ToArray(), normals.ToArray(), texCoords.ToArray(), indices.ToArray());
    }

    private static MeshData BuildCylinder(float radius, float height, int segments)
    {
        var positions = new List<float>();
        var normals = new List<float>();
        var texCoords = new List<float>();
        var indices = new List<uint>();
        float half = height / 2f;
        for (int segment = 0; segment <= segments; segment++)
        {
            float theta = 2f * MathF.PI * segment / segments;
            float x = MathF.Cos(theta);
            float z = MathF.Sin(theta);
            positions.AddRange(new[] { x * radius, -half, z * radius });
            normals.AddRange(new[] { x, 0f, z });
            texCoords.AddRange(new[] { (float)segment / segments, 0f });
            positions.AddRange(new[] { x * radius, half, z * radius });
            normals.AddRange(new[] { x, 0f, z });
            texCoords.AddRange(new[] { (float)segment / segments, 1f });
        }

        for (int segment = 0; segment < segments; segment++)
        {
            uint a = (uint)(segment * 2);
            uint b = a + 1;
            uint c = a + 2;
            uint d = a + 3;
            indices.AddRange(new[] { a, c, b, b, c, d });
        }

        AddCylinderCap(positions, normals, texCoords, indices, radius, half, segments, true);
        AddCylinderCap(positions, normals, texCoords, indices, radius, -half, segments, false);
        return new MeshData(positions.ToArray(), normals.ToArray(), texCoords.ToArray(), indices.ToArray());
    }

    private static void AddCylinderCap(
        List<float> positions,
        List<float> normals,
        List<float> texCoords,
        List<uint> indices,
        float radius,
        float y,
        int segments,
        bool top)
    {
        float normalY = top ? 1f : -1f;
        uint center = (uint)(positions.Count / 3);
        positions.AddRange(new[] { 0f, y, 0f });
        normals.AddRange(new[] { 0f, normalY, 0f });
        texCoords.AddRange(new[] { 0.5f, 0.5f });
        uint first = (uint)(positions.Count / 3);
        for (int segment = 0; segment <= segments; segment++)
        {
            float theta = 2f * MathF.PI * segment / segments;
            float x = MathF.Cos(theta);
            float z = MathF.Sin(theta);
            positions.AddRange(new[] { x * radius, y, z * radius });
            normals.AddRange(new[] { 0f, normalY, 0f });
            texCoords.AddRange(new[] { x * 0.5f + 0.5f, z * 0.5f + 0.5f });
        }

        for (int segment = 0; segment < segments; segment++)
        {
            uint a = first + (uint)segment;
            uint b = a + 1;
            if (top)
            {
                indices.AddRange(new[] { center, a, b });
            }
            else
            {
                indices.AddRange(new[] { center, b, a });
            }
        }
    }

    private static MeshData BuildCapsule(float radius, float totalHeight, int segments, int halfRings)
    {
        float cylinderHalf = MathF.Max(0f, (totalHeight - (2f * radius)) / 2f);
        var positions = new List<float>();
        var normals = new List<float>();
        var texCoords = new List<float>();
        var indices = new List<uint>();
        int rings = (halfRings * 2) + 1;
        for (int ring = 0; ring <= rings; ring++)
        {
            float phi = MathF.PI * ring / rings;
            float sinPhi = MathF.Sin(phi);
            float cosPhi = MathF.Cos(phi);
            float yOffset = cosPhi >= 0f ? cylinderHalf : -cylinderHalf;
            for (int segment = 0; segment <= segments; segment++)
            {
                float theta = 2f * MathF.PI * segment / segments;
                Vector3 normal = new(sinPhi * MathF.Cos(theta), cosPhi, sinPhi * MathF.Sin(theta));
                Vector3 position = (normal * radius) + new Vector3(0f, yOffset, 0f);
                positions.AddRange(new[] { position.X, position.Y, position.Z });
                normals.AddRange(new[] { normal.X, normal.Y, normal.Z });
                texCoords.AddRange(new[] { (float)segment / segments, 1f - (float)ring / rings });
            }
        }

        for (int ring = 0; ring < rings; ring++)
        {
            for (int segment = 0; segment < segments; segment++)
            {
                uint a = (uint)(ring * (segments + 1) + segment);
                uint b = a + 1;
                uint c = a + (uint)(segments + 1);
                uint d = c + 1;
                indices.AddRange(new[] { a, c, b, b, c, d });
            }
        }

        return new MeshData(positions.ToArray(), normals.ToArray(), texCoords.ToArray(), indices.ToArray());
    }

    private static void AddQuadVertex(
        List<float> positions,
        List<float> normals,
        List<float> texCoords,
        Vector3 position,
        Vector3 normal,
        float u,
        float v)
    {
        positions.AddRange(new[] { position.X, position.Y, position.Z });
        normals.AddRange(new[] { normal.X, normal.Y, normal.Z });
        texCoords.AddRange(new[] { u, v });
    }
}
