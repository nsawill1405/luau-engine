using LuauEngine.Assets;
using Xunit;

namespace LuauEngine.Editor.Tests;

// OBJ is right-handed and the world is left-handed, so import mirrors X and reverses winding
public sealed class ObjImportHandednessTests
{
    private const int Precision = 5;

    [Fact]
    public void AsymmetricTriangleImportsMirroredWithReversedWinding()
    {
        MeshData mesh = Import(
            "v 1 0 0\n" +
            "v 3 0 0\n" +
            "v 1 2 0.5\n" +
            "vn 0.6 0 0.8\n" +
            "f 1//1 2//1 3//1\n");

        Assert.Equal(new[] { -1f, 0f, 0f, -3f, 0f, 0f, -1f, 2f, 0.5f }, mesh.Positions);
        Assert.Equal(new uint[] { 0, 2, 1 }, mesh.Indices);
        Assert.Equal(-0.6f, mesh.Normals[0], Precision);
        Assert.Equal(0f, mesh.Normals[1], Precision);
        Assert.Equal(0.8f, mesh.Normals[2], Precision);
    }

    [Fact]
    public void ComputedNormalsFaceTheMirroredSide()
    {
        // counter-clockwise from +X in a right-handed file, so the face points along +X there
        MeshData mesh = Import(
            "v 0 0 0\n" +
            "v 0 1 0\n" +
            "v 0 0 1\n" +
            "f 1 2 3\n");

        for (int vertex = 0; vertex < 3; vertex++)
        {
            Assert.Equal(-1f, mesh.Normals[vertex * 3], Precision);
            Assert.Equal(0f, mesh.Normals[vertex * 3 + 1], Precision);
            Assert.Equal(0f, mesh.Normals[vertex * 3 + 2], Precision);
        }
    }

    private static MeshData Import(string objText)
    {
        using TempAssetProject project = new();
        project.WriteAsset("meshes/shape.obj", objText);
        AssetDatabase database = new(project.RootPath);
        database.Refresh();
        return database.Load<MeshData>(database.Assets[0].Id);
    }
}
