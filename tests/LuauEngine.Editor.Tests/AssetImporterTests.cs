using System.Buffers.Binary;
using LuauEngine.Assets;
using LuauEngine.Scene;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class AssetImporterTests
{
    private const string TinyPngBase64 =
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==";

    [Fact]
    public void TextureImporterDecodesPngToRgba()
    {
        using TempAssetProject project = new();
        project.WriteAssetBytes("textures/pixel.png", Convert.FromBase64String(TinyPngBase64));
        AssetDatabase database = new(project.RootPath);
        database.Refresh();
        AssetId id = database.Assets[0].Id;

        TextureData texture = database.Load<TextureData>(id);

        Assert.Equal(1, texture.Width);
        Assert.Equal(1, texture.Height);
        Assert.Equal(4, texture.Rgba8.Length);
    }

    [Fact]
    public void ObjImporterReadsEveryFaceFormatAndNegativeIndices()
    {
        using TempAssetProject project = new();
        project.WriteAsset(
            "meshes/triangle.obj",
            "v 0 0 0\n" +
            "v 1 0 0\n" +
            "v 0 1 0\n" +
            "vt 0 0\n" +
            "vt 1 0\n" +
            "vt 0 1\n" +
            "vn 0 0 1\n" +
            "f 1/1/1 2/2/1 3/3/1\n" +
            "f -3/-3/-1 -2/-2/-1 -1/-1/-1\n");
        AssetDatabase database = new(project.RootPath);
        database.Refresh();

        MeshData mesh = database.Load<MeshData>(database.Assets[0].Id);

        Assert.Equal(9, mesh.Positions.Length);
        Assert.Equal(9, mesh.Normals.Length);
        Assert.Equal(6, mesh.TexCoords.Length);
        Assert.Equal(6, mesh.Indices.Length);
        Assert.Equal(1.0f, mesh.Normals[2]);
    }

    [Fact]
    public void ObjImporterFanTriangulatesQuadsAndComputesMissingNormals()
    {
        using TempAssetProject project = new();
        project.WriteAsset(
            "meshes/quad.obj",
            "v 0 0 0\n" +
            "v 1 0 0\n" +
            "v 1 1 0\n" +
            "v 0 1 0\n" +
            "f 1 2 3 4\n");
        AssetDatabase database = new(project.RootPath);
        database.Refresh();

        MeshData mesh = database.Load<MeshData>(database.Assets[0].Id);

        Assert.Equal(6, mesh.Indices.Length);
        Assert.Equal(new uint[] { 0, 2, 1, 0, 3, 2 }, mesh.Indices);
        Assert.Equal(4, mesh.Positions.Length / 3);
        for (int vertexIndex = 0; vertexIndex < 4; vertexIndex++)
        {
            Assert.Equal(1.0f, mesh.Normals[vertexIndex * 3 + 2], precision: 5);
        }
    }

    [Fact]
    public void ObjImporterRejectsUnknownDirectiveWithLineNumber()
    {
        using TempAssetProject project = new();
        project.WriteAsset(
            "meshes/bad.obj",
            "v 0 0 0\n" +
            "mystery 1\n");
        AssetDatabase database = new(project.RootPath);
        database.Refresh();

        AssetImportException exception = Assert.Throws<AssetImportException>(
            () => database.Load<MeshData>(database.Assets[0].Id));

        Assert.Contains("line 2", exception.Message);
    }

    [Fact]
    public void WavImporterReadsPcm16MonoAndPcm8()
    {
        using TempAssetProject project = new();
        project.WriteAssetBytes("audio/mono.wav", CreateWav(1, 8000, 16, new byte[] { 0, 0, 0, 64 }));
        project.WriteAssetBytes("audio/eight.wav", CreateWav(1, 8000, 8, new byte[] { 128, 255 }));
        AssetDatabase database = new(project.RootPath);
        database.Refresh();

        AssetRecord monoRecord = database.Assets.Single(asset => asset.RelativePath.Contains("mono"));
        AssetRecord eightBitRecord = database.Assets.Single(asset => asset.RelativePath.Contains("eight"));
        AudioClipData mono = database.Load<AudioClipData>(monoRecord.Id);
        AudioClipData eightBit = database.Load<AudioClipData>(eightBitRecord.Id);

        Assert.Equal(1, mono.Channels);
        Assert.Equal(8000, mono.SampleRate);
        Assert.Equal(0.0f, mono.Samples[0], precision: 5);
        Assert.True(mono.Samples[1] > 0.49f && mono.Samples[1] < 0.51f);
        Assert.Equal(0.0f, eightBit.Samples[0], precision: 5);
        Assert.True(eightBit.Samples[1] > 0.99f);
    }

    [Fact]
    public void WavImporterReadsFloatStereoAndSkipsUnknownChunks()
    {
        using TempAssetProject project = new();
        byte[] sampleBytes = new byte[8];
        BinaryPrimitives.WriteSingleLittleEndian(sampleBytes.AsSpan(0, 4), 0.5f);
        BinaryPrimitives.WriteSingleLittleEndian(sampleBytes.AsSpan(4, 4), -0.5f);
        project.WriteAssetBytes(
            "audio/float.wav",
            CreateWav(2, 44100, 32, sampleBytes, useFloat: true, includeUnknownChunk: true));
        AssetDatabase database = new(project.RootPath);
        database.Refresh();

        AudioClipData clip = database.Load<AudioClipData>(database.Assets[0].Id);

        Assert.Equal(2, clip.Channels);
        Assert.Equal(44100, clip.SampleRate);
        Assert.Equal(0.5f, clip.Samples[0]);
        Assert.Equal(-0.5f, clip.Samples[1]);
    }

    [Fact]
    public void WavImporterRejectsTruncatedData()
    {
        using TempAssetProject project = new();
        byte[] wav = CreateWav(1, 8000, 16, new byte[] { 0, 0, 0, 0 });
        project.WriteAssetBytes("audio/truncated.wav", wav.Take(wav.Length - 3).ToArray());
        AssetDatabase database = new(project.RootPath);
        database.Refresh();

        Assert.Throws<AssetImportException>(() => database.Load<AudioClipData>(database.Assets[0].Id));
    }

    [Fact]
    public void MaterialImporterValidatesStrictJson()
    {
        using TempAssetProject project = new();
        Guid textureId = Guid.NewGuid();
        project.WriteAsset(
            "materials/crate.material",
            "{ \"formatVersion\": 1, \"baseColor\": \"#A0b1C2\", \"baseTexture\": \"" + textureId + "\", " +
            "\"roughness\": 0.5, \"metallic\": 0 }");
        AssetDatabase database = new(project.RootPath);
        database.Refresh();

        MaterialData material = database.Load<MaterialData>(database.Assets[0].Id);

        Assert.Equal("#A0b1C2", material.BaseColor);
        Assert.Equal(new AssetId(textureId), material.BaseTexture);
        Assert.Equal(0.5, material.Roughness);
        Assert.Equal(0.0, material.Metallic);
    }

    [Fact]
    public void MaterialImporterRejectsBadColorAndUnknownField()
    {
        AssertMaterialFailure(
            "{ \"formatVersion\": 1, \"baseColor\": \"red\", \"baseTexture\": null, " +
            "\"roughness\": 0.5, \"metallic\": 0 }",
            "baseColor");
        AssertMaterialFailure(
            "{ \"formatVersion\": 1, \"baseColor\": \"#ffffff\", \"baseTexture\": null, " +
            "\"roughness\": 0.5, \"metallic\": 0, \"extra\": 1 }",
            "unknown field");
    }

    [Fact]
    public void SceneAndScriptLoadAndWrongTypeThrows()
    {
        using TempAssetProject project = new();
        SceneDocument scene = new();
        scene.CreateObject("Root").AddComponent(new TransformComponent());
        project.WriteAsset("scenes/main.scene", SceneSerializer.Serialize(scene));
        project.WriteAsset("scripts/player.luau", "print('player')\n");
        AssetDatabase database = new(project.RootPath);
        database.Refresh();

        AssetRecord sceneRecord = database.Assets.Single(asset => asset.Type == AssetType.Scene);
        AssetRecord scriptRecord = database.Assets.Single(asset => asset.Type == AssetType.Script);
        SceneDocument loadedScene = database.Load<SceneDocument>(sceneRecord.Id);
        ScriptSource script = database.Load<ScriptSource>(scriptRecord.Id);

        Assert.Equal("Root", loadedScene.Objects[0].Name);
        Assert.Contains("player", script.Text);
        Assert.Throws<InvalidOperationException>(() => database.Load<TextureData>(scriptRecord.Id));
    }

    private static void AssertMaterialFailure(string json, string expectedMessage)
    {
        using TempAssetProject project = new();
        project.WriteAsset("materials/bad.material", json);
        AssetDatabase database = new(project.RootPath);
        database.Refresh();

        AssetImportException exception = Assert.Throws<AssetImportException>(
            () => database.Load<MaterialData>(database.Assets[0].Id));

        Assert.Contains(expectedMessage, exception.Message);
    }

    private static byte[] CreateWav(
        int channels,
        int sampleRate,
        int bitsPerSample,
        byte[] sampleBytes,
        bool useFloat = false,
        bool includeUnknownChunk = false)
    {
        using MemoryStream stream = new();
        using BinaryWriter writer = new(stream);
        int blockAlign = channels * bitsPerSample / 8;
        int byteRate = sampleRate * blockAlign;
        List<byte> chunks = new();
        byte[] formatChunk = CreateFormatChunk(
            channels,
            sampleRate,
            bitsPerSample,
            blockAlign,
            byteRate,
            useFloat);
        AppendChunk(chunks, "fmt ", formatChunk);
        if (includeUnknownChunk)
        {
            AppendChunk(chunks, "abcd", new byte[] { 1, 2, 3 });
        }

        AppendChunk(chunks, "data", sampleBytes);
        writer.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));
        writer.Write(chunks.Count + 4);
        writer.Write(System.Text.Encoding.ASCII.GetBytes("WAVE"));
        writer.Write(chunks.ToArray());
        return stream.ToArray();
    }

    private static byte[] CreateFormatChunk(
        int channels,
        int sampleRate,
        int bitsPerSample,
        int blockAlign,
        int byteRate,
        bool useFloat)
    {
        byte[] bytes = new byte[16];
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(0, 2), (ushort)(useFloat ? 3 : 1));
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(2, 2), (ushort)channels);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(4, 4), sampleRate);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(8, 4), byteRate);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(12, 2), (ushort)blockAlign);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(14, 2), (ushort)bitsPerSample);
        return bytes;
    }

    private static void AppendChunk(List<byte> output, string id, byte[] data)
    {
        output.AddRange(System.Text.Encoding.ASCII.GetBytes(id));
        byte[] sizeBytes = new byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(sizeBytes, data.Length);
        output.AddRange(sizeBytes);
        output.AddRange(data);
        if (data.Length % 2 != 0)
        {
            output.Add(0);
        }
    }
}
