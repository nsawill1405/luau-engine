using System.Numerics;
using LuauEngine.Assets;

namespace LuauEngine.Rendering;

// unit meshes centered on the origin. triangles follow the right-hand rule around their normal,
// the same as OBJ files, so the renderer culls them the same way as imported meshes.
public static partial class BuiltInMeshes
{
    public static readonly object CubeKey = new BuiltInMeshKey("cube");

    public static readonly object QuadKey = new BuiltInMeshKey("quad");

    public static readonly MeshData Cube = BuildCube();

    // faces -Z, toward a camera looking down +Z, with texture u running along +X (screen right)
    public static readonly MeshData Quad = BuildQuad();

    private static MeshData BuildCube()
    {
        MeshBuilder builder = new();
        // right is screen right for a camera outside the face looking at it with the world left-handed,
        // so textures read the same way on every side
        builder.AddFace(Vector3.UnitX, Vector3.UnitZ, Vector3.UnitY);
        builder.AddFace(-Vector3.UnitX, -Vector3.UnitZ, Vector3.UnitY);
        builder.AddFace(Vector3.UnitY, Vector3.UnitX, Vector3.UnitZ);
        builder.AddFace(-Vector3.UnitY, Vector3.UnitX, -Vector3.UnitZ);
        builder.AddFace(Vector3.UnitZ, -Vector3.UnitX, Vector3.UnitY);
        builder.AddFace(-Vector3.UnitZ, Vector3.UnitX, Vector3.UnitY);
        return builder.Build();
    }

    private static MeshData BuildQuad()
    {
        MeshBuilder builder = new();
        builder.AddFace(-Vector3.UnitZ, Vector3.UnitX, Vector3.UnitY, distanceFromCenter: 0f);
        return builder.Build();
    }

    private sealed record BuiltInMeshKey(string Name);

    private sealed class MeshBuilder
    {
        private const float HalfSize = 0.5f;

        private readonly List<float> _positions = new();
        private readonly List<float> _normals = new();
        private readonly List<float> _texCoords = new();
        private readonly List<uint> _indices = new();

        // right and up set the texture axes; the triangle order is picked so it follows the right-hand rule
        public void AddFace(Vector3 normal, Vector3 right, Vector3 up, float distanceFromCenter = HalfSize)
        {
            uint firstVertex = (uint)(_positions.Count / 3);
            Vector3 center = normal * distanceFromCenter;
            AddCorner(center - (right * HalfSize) - (up * HalfSize), normal, new Vector2(0f, 0f));
            AddCorner(center + (right * HalfSize) - (up * HalfSize), normal, new Vector2(1f, 0f));
            AddCorner(center + (right * HalfSize) + (up * HalfSize), normal, new Vector2(1f, 1f));
            AddCorner(center - (right * HalfSize) + (up * HalfSize), normal, new Vector2(0f, 1f));
            bool cornersFollowRightHandRule = Vector3.Dot(Vector3.Cross(right, up), normal) > 0f;
            if (cornersFollowRightHandRule)
            {
                AddTriangle(firstVertex, firstVertex + 1, firstVertex + 2);
                AddTriangle(firstVertex, firstVertex + 2, firstVertex + 3);
                return;
            }

            AddTriangle(firstVertex, firstVertex + 2, firstVertex + 1);
            AddTriangle(firstVertex, firstVertex + 3, firstVertex + 2);
        }

        public MeshData Build()
        {
            return new MeshData(_positions.ToArray(), _normals.ToArray(), _texCoords.ToArray(), _indices.ToArray());
        }

        private void AddTriangle(uint a, uint b, uint c)
        {
            _indices.Add(a);
            _indices.Add(b);
            _indices.Add(c);
        }

        private void AddCorner(Vector3 position, Vector3 normal, Vector2 texCoord)
        {
            _positions.Add(position.X);
            _positions.Add(position.Y);
            _positions.Add(position.Z);
            _normals.Add(normal.X);
            _normals.Add(normal.Y);
            _normals.Add(normal.Z);
            _texCoords.Add(texCoord.X);
            _texCoords.Add(texCoord.Y);
        }
    }
}
