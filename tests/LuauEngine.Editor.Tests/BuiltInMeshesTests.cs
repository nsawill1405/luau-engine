using System.Numerics;
using LuauEngine.Assets;
using LuauEngine.Rendering;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class BuiltInMeshesTests
{
    [Fact]
    public void CubeHasTwentyFourVerticesAndThirtySixIndices()
    {
        MeshData cube = BuiltInMeshes.Cube;

        Assert.Equal(24 * 3, cube.Positions.Length);
        Assert.Equal(24 * 3, cube.Normals.Length);
        Assert.Equal(24 * 2, cube.TexCoords.Length);
        Assert.Equal(36, cube.Indices.Length);
        Assert.All(cube.Indices, index => Assert.True(index < 24));
    }

    [Fact]
    public void CubeIsUnitSizedWithUnitNormals()
    {
        MeshData cube = BuiltInMeshes.Cube;

        Assert.All(cube.Positions, value => Assert.Equal(0.5f, MathF.Abs(value)));
        for (int vertex = 0; vertex < 24; vertex++)
        {
            Vector3 normal = ReadVector(cube.Normals, vertex);
            Assert.Equal(1f, normal.Length(), 5);
        }
    }

    [Fact]
    public void CubeTrianglesWindCounterClockwiseAroundTheirNormal()
    {
        MeshData cube = BuiltInMeshes.Cube;

        for (int triangle = 0; triangle < cube.Indices.Length; triangle += 3)
        {
            Vector3 a = ReadVector(cube.Positions, (int)cube.Indices[triangle]);
            Vector3 b = ReadVector(cube.Positions, (int)cube.Indices[triangle + 1]);
            Vector3 c = ReadVector(cube.Positions, (int)cube.Indices[triangle + 2]);
            Vector3 normal = ReadVector(cube.Normals, (int)cube.Indices[triangle]);
            Vector3 faceNormal = Vector3.Cross(b - a, c - a);
            Assert.True(Vector3.Dot(faceNormal, normal) > 0f);
        }
    }

    private static Vector3 ReadVector(float[] values, int vertex)
    {
        int offset = vertex * 3;
        return new Vector3(values[offset], values[offset + 1], values[offset + 2]);
    }
}
