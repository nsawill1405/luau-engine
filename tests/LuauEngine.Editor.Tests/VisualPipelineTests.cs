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

    [Fact]
    public void SpotConeAnglesSerializeOnlyForSpotLights()
    {
        LuauEngine.Scene.SceneDocument scene = new();
        scene.CreateObject("Spot").AddComponent(new LuauEngine.Scene.LightComponent
        {
            Kind = LuauEngine.Scene.LightKind.Spot,
            InnerConeAngleDegrees = 15.0,
            OuterConeAngleDegrees = 42.0
        });
        scene.CreateObject("Sun").AddComponent(new LuauEngine.Scene.LightComponent
        {
            Kind = LuauEngine.Scene.LightKind.Directional
        });

        string json = LuauEngine.Scene.SceneSerializer.Serialize(scene);

        Assert.Contains("\"innerConeAngleDegrees\": 15", json);
        Assert.Contains("\"outerConeAngleDegrees\": 42", json);
        Assert.Equal(1, json.Split("innerConeAngleDegrees").Length - 1);

        LuauEngine.Scene.SceneDocument loaded = LuauEngine.Scene.SceneSerializer.Deserialize(json);
        LuauEngine.Scene.LightComponent spot = loaded.Objects[0].GetComponent<LuauEngine.Scene.LightComponent>()!;
        Assert.Equal(15.0, spot.InnerConeAngleDegrees);
        Assert.Equal(42.0, spot.OuterConeAngleDegrees);
        LuauEngine.Scene.LightComponent sun = loaded.Objects[1].GetComponent<LuauEngine.Scene.LightComponent>()!;
        Assert.Equal(20.0, sun.InnerConeAngleDegrees);
        Assert.Equal(35.0, sun.OuterConeAngleDegrees);
    }

    [Fact]
    public void SpotConeAnglesDefaultWhenOmitted()
    {
        string json = """
            {
              "formatVersion": 1,
              "objects": [
                {
                  "id": "10340518-6f35-4580-9ccd-986b75942a97",
                  "parentId": null,
                  "name": "Spot",
                  "components": [
                    {
                      "type": "light",
                      "version": 1,
                      "data": { "kind": "spot", "color": "#FFFFFF", "intensity": 1 }
                    }
                  ]
                }
              ]
            }
            """;

        LuauEngine.Scene.LightComponent light = LuauEngine.Scene.SceneSerializer.Deserialize(json)
            .Objects[0].GetComponent<LuauEngine.Scene.LightComponent>()!;

        Assert.Equal(LuauEngine.Scene.LightKind.Spot, light.Kind);
        Assert.Equal(20.0, light.InnerConeAngleDegrees);
        Assert.Equal(35.0, light.OuterConeAngleDegrees);
    }

    [Theory]
    [InlineData(45.0, 30.0)]
    [InlineData(90.0, 90.0)]
    [InlineData(0.0, 30.0)]
    [InlineData(-5.0, 30.0)]
    [InlineData(double.NaN, 30.0)]
    public void RejectsInvalidSpotConeAngles(double innerDegrees, double outerDegrees)
    {
        LuauEngine.Scene.SceneDocument scene = new();
        scene.CreateObject("Spot").AddComponent(new LuauEngine.Scene.LightComponent
        {
            Kind = LuauEngine.Scene.LightKind.Spot,
            InnerConeAngleDegrees = innerDegrees,
            OuterConeAngleDegrees = outerDegrees
        });

        Assert.Throws<LuauEngine.Scene.SceneSerializationException>(
            () => LuauEngine.Scene.SceneValidator.Validate(scene));
    }

    [Fact]
    public void AcceptsValidSpotConeAngles()
    {
        LuauEngine.Scene.SceneDocument scene = new();
        scene.CreateObject("Spot").AddComponent(new LuauEngine.Scene.LightComponent
        {
            Kind = LuauEngine.Scene.LightKind.Spot,
            InnerConeAngleDegrees = 20.0,
            OuterConeAngleDegrees = 20.0
        });

        LuauEngine.Scene.SceneValidator.Validate(scene);
    }

    [Fact]
    public void SpotLightExtractsWithDirectionAndConeCosines()
    {
        LuauEngine.Scene.SceneDocument document = new();
        LuauEngine.Scene.SceneObject spot = RenderTestScene.AddObject(
            document, "Spot", new LuauEngine.Scene.Vector3(0, 3, 0));
        spot.AddComponent(new LuauEngine.Scene.LightComponent
        {
            Kind = LuauEngine.Scene.LightKind.Spot,
            Color = "#FF0000",
            Intensity = 4.0,
            InnerConeAngleDegrees = 30.0,
            OuterConeAngleDegrees = 60.0
        });
        RenderTestScene.TransformOf(spot).RotationDegrees = new LuauEngine.Scene.Vector3(90, 0, 0);

        LuauEngine.Rendering.RenderFrameRequest request = LuauEngine.Rendering.SceneRenderExtractor.Extract(
            document, null, null, 64, 64, false);

        LuauEngine.Rendering.SpotLight extracted = Assert.Single(request.Lights.Spots);
        Assert.Equal(new System.Numerics.Vector3(0, 3, 0), extracted.Position);
        Assert.True(System.Numerics.Vector3.Distance(extracted.Direction, -System.Numerics.Vector3.UnitY) < 0.001f,
            "rotated 90 about X the cone points straight down, got " + extracted.Direction);
        Assert.Equal(1f, extracted.Color.X);
        Assert.Equal(4f, extracted.Intensity);
        Assert.Equal(MathF.Cos(30f * MathF.PI / 180f), extracted.InnerCos, 4);
        Assert.Equal(MathF.Cos(60f * MathF.PI / 180f), extracted.OuterCos, 4);
    }

    [Fact]
    public void SpotLightLightsPixelsInsideTheConeOnGpu()
    {
        const int width = 320;
        const int height = 180;
        LuauEngine.Scene.SceneDocument document = new();
        LuauEngine.Scene.SceneObject floor = RenderTestScene.AddObject(
            document, "Floor", LuauEngine.Scene.Vector3.Zero);
        floor.AddComponent(new LuauEngine.Scene.MeshRendererComponent { MeshAssetId = "builtin:plane" });
        RenderTestScene.TransformOf(floor).Scale = new LuauEngine.Scene.Vector3(30, 1, 30);
        LuauEngine.Scene.SceneObject spot = RenderTestScene.AddObject(
            document, "Spot", new LuauEngine.Scene.Vector3(0, 3, 0));
        spot.AddComponent(new LuauEngine.Scene.LightComponent
        {
            Kind = LuauEngine.Scene.LightKind.Spot,
            Color = "#FFFFFF",
            Intensity = 6.0,
            InnerConeAngleDegrees = 15.0,
            OuterConeAngleDegrees = 35.0
        });
        RenderTestScene.TransformOf(spot).RotationDegrees = new LuauEngine.Scene.Vector3(90, 0, 0);

        LuauEngine.Rendering.RenderFrameRequest extracted = LuauEngine.Rendering.SceneRenderExtractor.Extract(
            document, null, null, width, height, false);
        Assert.Single(extracted.Lights.Spots);

        System.Numerics.Quaternion lookDown = System.Numerics.Quaternion.CreateFromAxisAngle(
            System.Numerics.Vector3.UnitX, 90f * MathF.PI / 180f);
        LuauEngine.Rendering.RenderCamera camera = LuauEngine.Rendering.RenderCamera.Perspective(
            new System.Numerics.Vector3(0, 7, 0),
            lookDown,
            50f,
            width / (float)height,
            0.1f,
            100f);
        LuauEngine.Rendering.RenderFrameRequest request = extracted with { Camera = camera };
        using LuauEngine.Rendering.SceneRenderer renderer = new(width, height);

        LuauEngine.Rendering.RenderedFrame frame = renderer.Render(request);

        int center = ((height / 2) * width + (width / 2)) * 4;
        int corner = (10 * width + 10) * 4;
        int centerBrightness = frame.RgbaPixels[center] + frame.RgbaPixels[center + 1] + frame.RgbaPixels[center + 2];
        int cornerBrightness = frame.RgbaPixels[corner] + frame.RgbaPixels[corner + 1] + frame.RgbaPixels[corner + 2];
        Assert.True(centerBrightness > 300, "cone center is lit, got " + centerBrightness);
        Assert.True(centerBrightness > cornerBrightness * 2,
            "center " + centerBrightness + " far outshines corner " + cornerBrightness);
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
