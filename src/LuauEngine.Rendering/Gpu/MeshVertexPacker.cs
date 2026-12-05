using LuauEngine.Assets;

namespace LuauEngine.Rendering;

// interleaves MeshData into position, normal, texcoord vertices for the lit and sprite pipelines
internal static class MeshVertexPacker
{
    public const int FloatsPerVertex = 8;

    public static float[] Pack(MeshData mesh)
    {
        ArgumentNullException.ThrowIfNull(mesh);
        if (mesh.Positions.Length % 3 != 0)
        {
            throw new ArgumentException("Mesh positions must be a multiple of three floats.", nameof(mesh));
        }

        int vertexCount = mesh.Positions.Length / 3;
        bool normalsMatch = mesh.Normals.Length == vertexCount * 3;
        bool texCoordsMatch = mesh.TexCoords.Length == vertexCount * 2;
        if (!normalsMatch || !texCoordsMatch)
        {
            throw new ArgumentException(
                "Mesh normals and texture coordinates must match the vertex count.",
                nameof(mesh));
        }

        if (mesh.Indices.Length == 0 || mesh.Indices.Length % 3 != 0)
        {
            throw new ArgumentException("Mesh indices must describe at least one whole triangle.", nameof(mesh));
        }

        foreach (uint index in mesh.Indices)
        {
            if (index >= vertexCount)
            {
                throw new ArgumentException("Mesh index " + index + " is past the last vertex.", nameof(mesh));
            }
        }

        float[] vertices = new float[vertexCount * FloatsPerVertex];
        for (int vertexIndex = 0; vertexIndex < vertexCount; vertexIndex++)
        {
            int target = vertexIndex * FloatsPerVertex;
            int source3 = vertexIndex * 3;
            int source2 = vertexIndex * 2;
            vertices[target] = mesh.Positions[source3];
            vertices[target + 1] = mesh.Positions[source3 + 1];
            vertices[target + 2] = mesh.Positions[source3 + 2];
            vertices[target + 3] = mesh.Normals[source3];
            vertices[target + 4] = mesh.Normals[source3 + 1];
            vertices[target + 5] = mesh.Normals[source3 + 2];
            vertices[target + 6] = mesh.TexCoords[source2];
            vertices[target + 7] = mesh.TexCoords[source2 + 1];
        }

        return vertices;
    }
}
