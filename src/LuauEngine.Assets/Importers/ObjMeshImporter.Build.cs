namespace LuauEngine.Assets.Importers;

internal static partial class ObjMeshImporter
{
    private static MeshData BuildMesh(
        string path,
        List<float> sourcePositions,
        List<float> sourceTexCoords,
        List<float> sourceNormals,
        List<FaceVertex[]> faces)
    {
        Dictionary<FaceVertex, uint> vertexIndices = new();
        List<FaceVertex> vertices = new();
        List<uint> indices = new();
        foreach (FaceVertex[] face in faces)
        {
            uint[] faceIndices = face.Select(vertex => GetVertexIndex(vertex, vertexIndices, vertices)).ToArray();
            for (int triangleIndex = 1; triangleIndex < faceIndices.Length - 1; triangleIndex++)
            {
                // swapped second and third corners undo the winding flip that negating X caused
                indices.Add(faceIndices[0]);
                indices.Add(faceIndices[triangleIndex + 1]);
                indices.Add(faceIndices[triangleIndex]);
            }
        }

        float[] positions = new float[vertices.Count * 3];
        float[] normals = new float[vertices.Count * 3];
        float[] texCoords = new float[vertices.Count * 2];
        double[] normalSums = new double[vertices.Count * 3];
        for (int vertexIndex = 0; vertexIndex < vertices.Count; vertexIndex++)
        {
            FaceVertex vertex = vertices[vertexIndex];
            Copy3(sourcePositions, vertex.PositionIndex * 3, positions, vertexIndex * 3);
            if (vertex.TexCoordIndex >= 0)
            {
                texCoords[vertexIndex * 2] = sourceTexCoords[vertex.TexCoordIndex * 2];
                texCoords[vertexIndex * 2 + 1] = sourceTexCoords[vertex.TexCoordIndex * 2 + 1];
            }

            if (vertex.NormalIndex >= 0)
            {
                Copy3(sourceNormals, vertex.NormalIndex * 3, normals, vertexIndex * 3);
            }
        }

        AccumulateMissingNormals(positions, indices, normalSums);
        for (int vertexIndex = 0; vertexIndex < vertices.Count; vertexIndex++)
        {
            if (vertices[vertexIndex].NormalIndex >= 0)
            {
                continue;
            }

            int offset = vertexIndex * 3;
            double x = normalSums[offset];
            double y = normalSums[offset + 1];
            double z = normalSums[offset + 2];
            double length = Math.Sqrt(x * x + y * y + z * z);
            if (length <= 1e-12)
            {
                throw new AssetImportException(
                    "Mesh '" + path + "' has a degenerate face and cannot compute missing normals.");
            }

            normals[offset] = (float)(x / length);
            normals[offset + 1] = (float)(y / length);
            normals[offset + 2] = (float)(z / length);
        }

        return new MeshData(positions, normals, texCoords, indices.ToArray());
    }

    private static void AccumulateMissingNormals(float[] positions, List<uint> indices, double[] normalSums)
    {
        for (int triangleIndex = 0; triangleIndex < indices.Count; triangleIndex += 3)
        {
            int a = checked((int)indices[triangleIndex]) * 3;
            int b = checked((int)indices[triangleIndex + 1]) * 3;
            int c = checked((int)indices[triangleIndex + 2]) * 3;
            double abX = positions[b] - positions[a];
            double abY = positions[b + 1] - positions[a + 1];
            double abZ = positions[b + 2] - positions[a + 2];
            double acX = positions[c] - positions[a];
            double acY = positions[c + 1] - positions[a + 1];
            double acZ = positions[c + 2] - positions[a + 2];
            double normalX = abY * acZ - abZ * acY;
            double normalY = abZ * acX - abX * acZ;
            double normalZ = abX * acY - abY * acX;
            AddNormal(normalSums, a, normalX, normalY, normalZ);
            AddNormal(normalSums, b, normalX, normalY, normalZ);
            AddNormal(normalSums, c, normalX, normalY, normalZ);
        }
    }

    private static uint GetVertexIndex(
        FaceVertex vertex,
        Dictionary<FaceVertex, uint> vertexIndices,
        List<FaceVertex> vertices)
    {
        if (vertexIndices.TryGetValue(vertex, out uint index))
        {
            return index;
        }

        index = checked((uint)vertices.Count);
        vertexIndices.Add(vertex, index);
        vertices.Add(vertex);
        return index;
    }
}
