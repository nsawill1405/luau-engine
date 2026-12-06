using System.Text;
using LuauEngine.Assets;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class VisualPipelineTests
{
    [Fact]
    public void GltfWithBase64BufferImportsTriangle()
    {
        using TempAssetProject project = new();
        float[] positions = { 0f, 0f, 0f, 1f, 0f, 0f, 0f, 1f, 0f };
        byte[] binary = FloatsToBytes(positions);
        string base64 = Convert.ToBase64String(binary);
        string gltf = """
            {
              "asset": { "version": "2.0" },
              "buffers": [ { "uri": "data:application/octet-stream;base64,BASE64DATA", "byteLength": LENGTH } ],
              "bufferViews": [ { "buffer": 0, "byteOffset": 0, "byteLength": LENGTH } ],
              "accessors": [
                { "bufferView": 0, "componentType": 5126, "count": 3, "type": "VEC3" }
              ],
              "meshes": [ { "primitives": [ { "attributes": { "POSITION": 0 } } ] } ]
            }
            """.Replace("BASE64DATA", base64).Replace("LENGTH", binary.Length.ToString());
        string path = project.WriteAsset("meshes/tri.gltf", gltf);

        MeshData mesh = InvokeImporter(path);

        Assert.Equal(9, mesh.Positions.Length);
        Assert.Equal(9, mesh.Normals.Length);
        Assert.Equal(6, mesh.TexCoords.Length);
        Assert.Equal(3, mesh.Indices.Length);
        Assert.Equal(0f, mesh.Positions[0]);
        Assert.Equal(-1f, mesh.Positions[3]);
    }

    [Fact]
    public void GlbBinaryContainerImportsIndexedTriangle()
    {
        using TempAssetProject project = new();
        float[] positions = { 0f, 0f, 0f, 1f, 0f, 0f, 0f, 1f, 0f };
        float[] normals = { 0f, 0f, 1f, 0f, 0f, 1f, 0f, 0f, 1f };
        float[] uvs = { 0f, 0f, 1f, 0f, 0f, 1f };
        ushort[] indices = { 0, 1, 2 };
        byte[] positionBytes = FloatsToBytes(positions);
        byte[] normalBytes = FloatsToBytes(normals);
        byte[] uvBytes = FloatsToBytes(uvs);
        byte[] indexBytes = UshortsToBytes(indices);
        var binary = new List<byte>();
        binary.AddRange(positionBytes);
        binary.AddRange(normalBytes);
        binary.AddRange(uvBytes);
        binary.AddRange(indexBytes);
        int positionLength = positionBytes.Length;
        int normalLength = normalBytes.Length;
        int uvLength = uvBytes.Length;

        string json = """
            {
              "asset": { "version": "2.0" },
              "buffers": [ { "byteLength": TOTALLENGTH } ],
              "bufferViews": [
                { "buffer": 0, "byteOffset": 0, "byteLength": POSLEN },
                { "buffer": 0, "byteOffset": POSLEN, "byteLength": NORMLEN },
                { "buffer": 0, "byteOffset": POSNORM, "byteLength": UVLEN },
                { "buffer": 0, "byteOffset": POSUV, "byteLength": IDXLEN }
              ],
              "accessors": [
                { "bufferView": 0, "componentType": 5126, "count": 3, "type": "VEC3" },
                { "bufferView": 1, "componentType": 5126, "count": 3, "type": "VEC3" },
                { "bufferView": 2, "componentType": 5126, "count": 3, "type": "VEC2" },
                { "bufferView": 3, "componentType": 5123, "count": 3, "type": "SCALAR" }
              ],
              "meshes": [ {
                "primitives": [ {
                  "attributes": { "POSITION": 0, "NORMAL": 1, "TEXCOORD_0": 2 },
                  "indices": 3
                } ]
              } ]
            }
            """
            .Replace("TOTALLENGTH", binary.Count.ToString())
            .Replace("POSNORM", (positionLength + normalLength).ToString())
            .Replace("POSUV", (positionLength + normalLength + uvLength).ToString())
            .Replace("POSLEN", positionLength.ToString())
            .Replace("NORMLEN", normalLength.ToString())
            .Replace("UVLEN", uvLength.ToString())
            .Replace("IDXLEN", indexBytes.Length.ToString());

        byte[] jsonBytes = Pad4(Encoding.UTF8.GetBytes(json), (byte)' ');
        byte[] binBytes = Pad4(binary.ToArray(), (byte)0);
        string glbPath = Path.Combine(project.AssetsPath, "meshes", "tri.glb");
        Directory.CreateDirectory(Path.GetDirectoryName(glbPath)!);
        using (var stream = new MemoryStream())
        {
            using var writer = new BinaryWriter(stream);
            writer.Write(0x46546C67u);
            writer.Write(2u);
            writer.Write((uint)(12 + 8 + jsonBytes.Length + 8 + binBytes.Length));
            writer.Write((uint)jsonBytes.Length);
            writer.Write(0x4E4F534Au);
            writer.Write(jsonBytes);
            writer.Write((uint)binBytes.Length);
            writer.Write(0x004E4942u);
            writer.Write(binBytes);
            File.WriteAllBytes(glbPath, stream.ToArray());
        }

        MeshData mesh = InvokeImporter(glbPath);

        Assert.Equal(9, mesh.Positions.Length);
        Assert.Equal(9, mesh.Normals.Length);
        Assert.Equal(1f, mesh.Normals[2]);
        Assert.Equal(6, mesh.TexCoords.Length);
        Assert.Equal(1f, mesh.TexCoords[2]);
        Assert.Equal(3, mesh.Indices.Length);
        Assert.Equal(0u, mesh.Indices[0]);
        Assert.Equal(2u, mesh.Indices[1]);
        Assert.Equal(1u, mesh.Indices[2]);
    }

    [Fact]
    public void CorruptGlbHeaderThrowsAssetImportException()
    {
        using TempAssetProject project = new();
        string path = Path.Combine(project.AssetsPath, "meshes", "bad.glb");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, new byte[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12 });

        Assert.Throws<AssetImportException>(() => InvokeImporter(path));
    }

    [Fact]
    public void AssetDatabaseRoutesGlbFilesToMeshType()
    {
        using TempAssetProject project = new();
        project.WriteAsset("meshes/anything.glb", "placeholder");
        var database = new AssetDatabase(project.RootPath);
        database.Refresh();

        Assert.True(database.TryGetId("assets/meshes/anything.glb", out AssetId id));
        Assert.True(database.TryGetRecord(id, out AssetRecord record));
        Assert.Equal(AssetType.Mesh, record.Type);
    }

    private static MeshData InvokeImporter(string path)
    {
        var method = typeof(AssetDatabase).Assembly
            .GetType("LuauEngine.Assets.Importers.GltfMeshImporter")!
            .GetMethod("Import", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)!;
        try
        {
            return (MeshData)method.Invoke(null, new object[] { path })!;
        }
        catch (System.Reflection.TargetInvocationException exception) when (exception.InnerException is not null)
        {
            throw exception.InnerException;
        }
    }

    private static byte[] FloatsToBytes(float[] values)
    {
        var bytes = new byte[values.Length * 4];
        for (int index = 0; index < values.Length; index++)
        {
            BitConverter.GetBytes(values[index]).CopyTo(bytes, index * 4);
        }

        return bytes;
    }

    private static byte[] UshortsToBytes(ushort[] values)
    {
        var bytes = new byte[values.Length * 2];
        for (int index = 0; index < values.Length; index++)
        {
            BitConverter.GetBytes(values[index]).CopyTo(bytes, index * 2);
        }

        return bytes;
    }

    private static byte[] Pad4(byte[] bytes, byte padding)
    {
        int remainder = bytes.Length % 4;
        if (remainder == 0)
        {
            return bytes;
        }

        var padded = new byte[bytes.Length + (4 - remainder)];
        bytes.CopyTo(padded, 0);
        for (int index = bytes.Length; index < padded.Length; index++)
        {
            padded[index] = padding;
        }

        return padded;
    }
}
