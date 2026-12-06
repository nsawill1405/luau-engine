using System.Text;
using System.Text.Json;

namespace LuauEngine.Assets.Importers;

// minimal gltf 2.0 importer: merges every mesh primitive into one MeshData.
// positions and normals follow the obj importer's handedness conversion (negate x, reverse winding)
// since gltf is right-handed like obj.
internal static class GltfMeshImporter
{
    private const uint GlbMagic = 0x46546C67;
    private const uint JsonChunkType = 0x4E4F534A;
    private const uint BinChunkType = 0x004E4942;

    private const int ComponentByte = 5121;
    private const int ComponentUnsignedShort = 5123;
    private const int ComponentUnsignedInt = 5125;
    private const int ComponentFloat = 5126;

    internal static MeshData Import(string path)
    {
        string extension = Path.GetExtension(path);
        JsonDocument json;
        byte[]? binaryChunk = null;
        if (extension.Equals(".glb", StringComparison.OrdinalIgnoreCase))
        {
            binaryChunk = ReadGlb(path, out json);
        }
        else
        {
            try
            {
                json = JsonDocument.Parse(File.ReadAllText(path));
            }
            catch (JsonException exception)
            {
                throw new AssetImportException("glTF '" + path + "' is invalid JSON: " + exception.Message, exception);
            }
        }

        using (json)
        {
            byte[][] buffers = ReadBuffers(json.RootElement, binaryChunk, path);
            return ReadMeshes(json.RootElement, buffers, path);
        }
    }

    private static byte[]? ReadGlb(string path, out JsonDocument json)
    {
        byte[] bytes = File.ReadAllBytes(path);
        if (bytes.Length < 12)
        {
            throw Error(path, "is too short for a GLB header.");
        }

        using var reader = new BinaryReader(new MemoryStream(bytes));
        uint magic = reader.ReadUInt32();
        if (magic != GlbMagic)
        {
            throw Error(path, "has a bad GLB magic number.");
        }

        uint version = reader.ReadUInt32();
        if (version != 2)
        {
            throw Error(path, "has unsupported GLB version " + version + ".");
        }

        reader.ReadUInt32();
        uint jsonLength = reader.ReadUInt32();
        uint jsonType = reader.ReadUInt32();
        if (jsonType != JsonChunkType)
        {
            throw Error(path, "has no leading JSON chunk.");
        }

        byte[] jsonBytes = reader.ReadBytes((int)jsonLength);
        if (jsonBytes.Length < jsonLength)
        {
            throw Error(path, "has a truncated JSON chunk.");
        }

        try
        {
            json = JsonDocument.Parse(jsonBytes);
        }
        catch (JsonException exception)
        {
            throw new AssetImportException("GLB '" + path + "' has invalid JSON: " + exception.Message, exception);
        }

        long remaining = bytes.Length - reader.BaseStream.Position;
        if (remaining < 8)
        {
            return null;
        }

        uint binLength = reader.ReadUInt32();
        uint binType = reader.ReadUInt32();
        if (binType != BinChunkType)
        {
            throw Error(path, "has a non-BIN second chunk.");
        }

        byte[] binaryChunk = reader.ReadBytes((int)binLength);
        if (binaryChunk.Length < binLength)
        {
            throw Error(path, "has a truncated BIN chunk.");
        }

        return binaryChunk;
    }

    private static byte[][] ReadBuffers(JsonElement root, byte[]? binaryChunk, string path)
    {
        if (!root.TryGetProperty("buffers", out JsonElement buffersElement))
        {
            return Array.Empty<byte[]>();
        }

        var buffers = new List<byte[]>();
        int index = 0;
        foreach (JsonElement buffer in buffersElement.EnumerateArray())
        {
            if (buffer.TryGetProperty("uri", out JsonElement uriElement))
            {
                string uri = uriElement.GetString() ?? string.Empty;
                const string base64Prefix = "data:application/octet-stream;base64,";
                const string base64ShortPrefix = "data:;base64,";
                if (uri.StartsWith(base64Prefix, StringComparison.Ordinal))
                {
                    buffers.Add(Convert.FromBase64String(uri[base64Prefix.Length..]));
                }
                else if (uri.StartsWith(base64ShortPrefix, StringComparison.Ordinal))
                {
                    buffers.Add(Convert.FromBase64String(uri[base64ShortPrefix.Length..]));
                }
                else
                {
                    string binaryPath = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(path)!, uri));
                    if (!File.Exists(binaryPath))
                    {
                        throw Error(path, "references missing buffer '" + uri + "'.");
                    }

                    buffers.Add(File.ReadAllBytes(binaryPath));
                }
            }
            else if (index == 0 && binaryChunk is not null)
            {
                buffers.Add(binaryChunk);
            }
            else
            {
                throw Error(path, "has a buffer with no uri and no GLB binary chunk.");
            }

            index++;
        }

        return buffers.ToArray();
    }

    private static MeshData ReadMeshes(JsonElement root, byte[][] buffers, string path)
    {
        if (!root.TryGetProperty("meshes", out JsonElement meshes))
        {
            throw Error(path, "has no meshes.");
        }

        var positions = new List<float>();
        var normals = new List<float>();
        var texCoords = new List<float>();
        var indices = new List<uint>();
        JsonElement accessors = root.GetProperty("accessors");
        JsonElement bufferViews = root.GetProperty("bufferViews");
        foreach (JsonElement mesh in meshes.EnumerateArray())
        {
            foreach (JsonElement primitive in mesh.GetProperty("primitives").EnumerateArray())
            {
                ReadPrimitive(primitive, accessors, bufferViews, buffers, positions, normals, texCoords, indices, path);
            }
        }

        if (positions.Count == 0)
        {
            throw Error(path, "contains no vertex data.");
        }

        return new MeshData(positions.ToArray(), normals.ToArray(), texCoords.ToArray(), indices.ToArray());
    }

    private static void ReadPrimitive(
        JsonElement primitive,
        JsonElement accessors,
        JsonElement bufferViews,
        byte[][] buffers,
        List<float> positions,
        List<float> normals,
        List<float> texCoords,
        List<uint> indices,
        string path)
    {
        JsonElement attributes = primitive.GetProperty("attributes");
        if (!attributes.TryGetProperty("POSITION", out JsonElement positionAccessorElement))
        {
            throw Error(path, "has a primitive with no POSITION attribute.");
        }

        float[] positionData = ReadFloatAccessor(
            accessors, bufferViews, buffers, positionAccessorElement.GetInt32(), 3, path);
        int vertexCount = positionData.Length / 3;
        float[]? normalData = null;
        if (attributes.TryGetProperty("NORMAL", out JsonElement normalAccessorElement))
        {
            normalData = ReadFloatAccessor(accessors, bufferViews, buffers, normalAccessorElement.GetInt32(), 3, path);
        }

        float[]? texCoordData = null;
        if (attributes.TryGetProperty("TEXCOORD_0", out JsonElement texCoordAccessorElement))
        {
            texCoordData = ReadFloatAccessor(
                accessors, bufferViews, buffers, texCoordAccessorElement.GetInt32(), 2, path);
        }

        uint baseVertex = (uint)(positions.Count / 3);
        var localIndices = new List<uint>();
        if (primitive.TryGetProperty("indices", out JsonElement indicesElement))
        {
            JsonElement accessor = accessors[indicesElement.GetInt32()];
            int componentType = accessor.GetProperty("componentType").GetInt32();
            int count = accessor.GetProperty("count").GetInt32();
            byte[] bytes = AccessorBytes(accessor, bufferViews, buffers, path);
            for (int index = 0; index < count; index++)
            {
                localIndices.Add(componentType switch
                {
                    ComponentByte => bytes[index],
                    ComponentUnsignedShort => BitConverter.ToUInt16(bytes, index * 2),
                    ComponentUnsignedInt => BitConverter.ToUInt32(bytes, index * 4),
                    _ => throw Error(path, "has unsupported index component type " + componentType + ".")
                });
            }
        }
        else
        {
            for (uint index = 0; index < vertexCount; index++)
            {
                localIndices.Add(index);
            }
        }

        // gltf is right-handed like obj: negate x and reverse the winding so faces stay outward
        int positionStart = positions.Count;
        for (int vertex = 0; vertex < vertexCount; vertex++)
        {
            positions.Add(-positionData[vertex * 3]);
            positions.Add(positionData[(vertex * 3) + 1]);
            positions.Add(positionData[(vertex * 3) + 2]);
            texCoords.Add(texCoordData?[vertex * 2] ?? 0f);
            texCoords.Add(texCoordData?[(vertex * 2) + 1] ?? 0f);
        }

        if (normalData is not null)
        {
            for (int vertex = 0; vertex < vertexCount; vertex++)
            {
                normals.Add(-normalData[vertex * 3]);
                normals.Add(normalData[(vertex * 3) + 1]);
                normals.Add(normalData[(vertex * 3) + 2]);
            }
        }
        else
        {
            for (int vertex = 0; vertex < vertexCount; vertex++)
            {
                normals.AddRange(new[] { 0f, 0f, 0f });
            }

            ComputeFlatNormals(positions, normals, localIndices, positionStart);
        }

        for (int triangle = 0; triangle + 2 < localIndices.Count; triangle += 3)
        {
            indices.Add(baseVertex + localIndices[triangle]);
            indices.Add(baseVertex + localIndices[triangle + 2]);
            indices.Add(baseVertex + localIndices[triangle + 1]);
        }
    }

    private static void ComputeFlatNormals(
        List<float> positions,
        List<float> normals,
        List<uint> localIndices,
        int positionStart)
    {
        for (int triangle = 0; triangle + 2 < localIndices.Count; triangle += 3)
        {
            uint first = localIndices[triangle];
            uint second = localIndices[triangle + 1];
            uint third = localIndices[triangle + 2];
            int a = positionStart + ((int)first * 3);
            int b = positionStart + ((int)second * 3);
            int c = positionStart + ((int)third * 3);
            float ux = positions[b] - positions[a];
            float uy = positions[b + 1] - positions[a + 1];
            float uz = positions[b + 2] - positions[a + 2];
            float vx = positions[c] - positions[a];
            float vy = positions[c + 1] - positions[a + 1];
            float vz = positions[c + 2] - positions[a + 2];
            // reversed winding (as indexed) makes (u x v) the outward normal in the left-handed world
            float nx = (uz * vy) - (uy * vz);
            float ny = (ux * vz) - (uz * vx);
            float nz = (uy * vx) - (ux * vy);
            float length = MathF.Sqrt((nx * nx) + (ny * ny) + (nz * nz));
            if (length < 1e-8f)
            {
                continue;
            }

            foreach (uint corner in new[] { first, second, third })
            {
                int normalIndex = positionStart + ((int)corner * 3);
                normals[normalIndex] = nx / length;
                normals[normalIndex + 1] = ny / length;
                normals[normalIndex + 2] = nz / length;
            }
        }
    }

    private static float[] ReadFloatAccessor(
        JsonElement accessors,
        JsonElement bufferViews,
        byte[][] buffers,
        int accessorIndex,
        int components,
        string path)
    {
        JsonElement accessor = accessors[accessorIndex];
        if (accessor.GetProperty("componentType").GetInt32() != ComponentFloat)
        {
            throw Error(path, "has a non-float attribute accessor.");
        }

        int count = accessor.GetProperty("count").GetInt32();
        byte[] bytes = AccessorBytes(accessor, bufferViews, buffers, path);
        int byteOffset = 0;
        if (accessor.TryGetProperty("byteOffset", out JsonElement offsetElement))
        {
            byteOffset = offsetElement.GetInt32();
        }

        var values = new float[count * components];
        for (int index = 0; index < values.Length; index++)
        {
            values[index] = BitConverter.ToSingle(bytes, byteOffset + (index * 4));
        }

        return values;
    }

    private static byte[] AccessorBytes(JsonElement accessor, JsonElement bufferViews, byte[][] buffers, string path)
    {
        int viewIndex = accessor.GetProperty("bufferView").GetInt32();
        JsonElement view = bufferViews[viewIndex];
        int bufferIndex = view.GetProperty("buffer").GetInt32();
        if (bufferIndex >= buffers.Length)
        {
            throw Error(path, "references a missing buffer.");
        }

        byte[] buffer = buffers[bufferIndex];
        int viewOffset = 0;
        if (view.TryGetProperty("byteOffset", out JsonElement viewOffsetElement))
        {
            viewOffset = viewOffsetElement.GetInt32();
        }

        int viewLength = buffer.Length - viewOffset;
        if (view.TryGetProperty("byteLength", out JsonElement viewLengthElement))
        {
            viewLength = Math.Min(viewLength, viewLengthElement.GetInt32());
        }

        var slice = new byte[viewLength];
        Array.Copy(buffer, viewOffset, slice, 0, viewLength);
        return slice;
    }

    private static AssetImportException Error(string path, string message)
    {
        return new AssetImportException("glTF mesh '" + path + "' " + message);
    }
}
