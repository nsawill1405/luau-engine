using System.Globalization;

namespace LuauEngine.Assets.Importers;

// OBJ files come from right-handed tools like Blender, and the engine world is left-handed.
// like Unity, the importer negates X on positions and normals and reverses each triangle's winding,
// so models are not mirrored and their faces still wind clockwise on screen when seen from outside.
internal static partial class ObjMeshImporter
{
    private static readonly HashSet<string> IgnoredDirectives = new(StringComparer.Ordinal)
    {
        "o",
        "g",
        "s",
        "usemtl",
        "mtllib"
    };

    internal static MeshData Import(string path)
    {
        List<float> sourcePositions = new();
        List<float> sourceTexCoords = new();
        List<float> sourceNormals = new();
        List<FaceVertex[]> faces = new();
        string[] lines = File.ReadAllLines(path);
        for (int lineIndex = 0; lineIndex < lines.Length; lineIndex++)
        {
            int lineNumber = lineIndex + 1;
            string line = lines[lineIndex].Trim();
            if (line.Length == 0 || line.StartsWith('#'))
            {
                continue;
            }

            string[] parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            string directive = parts[0];
            if (IgnoredDirectives.Contains(directive))
            {
                continue;
            }

            if (directive == "v")
            {
                RequireCount(parts, 4, path, lineNumber);
                float positionX = ParseFloat(parts[1], path, lineNumber);
                sourcePositions.Add(-positionX);
                sourcePositions.Add(ParseFloat(parts[2], path, lineNumber));
                sourcePositions.Add(ParseFloat(parts[3], path, lineNumber));
                continue;
            }

            if (directive == "vt")
            {
                if (parts.Length is not 3 and not 4)
                {
                    throw Error(path, lineNumber, "vt requires two or three values.");
                }

                sourceTexCoords.Add(ParseFloat(parts[1], path, lineNumber));
                sourceTexCoords.Add(ParseFloat(parts[2], path, lineNumber));
                continue;
            }

            if (directive == "vn")
            {
                RequireCount(parts, 4, path, lineNumber);
                float normalX = ParseFloat(parts[1], path, lineNumber);
                sourceNormals.Add(-normalX);
                sourceNormals.Add(ParseFloat(parts[2], path, lineNumber));
                sourceNormals.Add(ParseFloat(parts[3], path, lineNumber));
                continue;
            }

            if (directive == "f")
            {
                if (parts.Length < 4)
                {
                    throw Error(path, lineNumber, "f requires at least three vertices.");
                }

                int positionCount = sourcePositions.Count / 3;
                int texCoordCount = sourceTexCoords.Count / 2;
                int normalCount = sourceNormals.Count / 3;
                FaceVertex[] face = parts.Skip(1)
                    .Select(token => ParseFaceVertex(
                        token,
                        positionCount,
                        texCoordCount,
                        normalCount,
                        path,
                        lineNumber))
                    .ToArray();
                faces.Add(face);
                continue;
            }

            throw Error(path, lineNumber, "Unknown OBJ directive '" + directive + "'.");
        }

        if (faces.Count == 0)
        {
            throw new AssetImportException("Mesh '" + path + "' does not contain any faces.");
        }

        return BuildMesh(path, sourcePositions, sourceTexCoords, sourceNormals, faces);
    }

    private static FaceVertex ParseFaceVertex(
        string token,
        int positionCount,
        int texCoordCount,
        int normalCount,
        string path,
        int lineNumber)
    {
        string[] parts = token.Split('/');
        if (parts.Length is < 1 or > 3 || parts[0].Length == 0)
        {
            throw Error(path, lineNumber, "Invalid face vertex '" + token + "'.");
        }

        if (parts.Length == 2 && parts[1].Length == 0)
        {
            throw Error(path, lineNumber, "Invalid face vertex '" + token + "'.");
        }

        if (parts.Length == 3 && parts[1].Length == 0 && parts[2].Length == 0)
        {
            throw Error(path, lineNumber, "Invalid face vertex '" + token + "'.");
        }

        int positionIndex = ResolveIndex(parts[0], positionCount, path, lineNumber);
        int texCoordIndex = -1;
        int normalIndex = -1;
        if (parts.Length >= 2 && parts[1].Length > 0)
        {
            texCoordIndex = ResolveIndex(parts[1], texCoordCount, path, lineNumber);
        }

        if (parts.Length == 3 && parts[2].Length > 0)
        {
            normalIndex = ResolveIndex(parts[2], normalCount, path, lineNumber);
        }

        return new FaceVertex(positionIndex, texCoordIndex, normalIndex);
    }

    private static int ResolveIndex(string text, int count, string path, int lineNumber)
    {
        if (!int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int index) || index == 0)
        {
            throw Error(path, lineNumber, "Invalid OBJ index '" + text + "'.");
        }

        int resolved = index > 0 ? index - 1 : count + index;
        if (resolved < 0 || resolved >= count)
        {
            throw Error(path, lineNumber, "OBJ index '" + text + "' is out of range.");
        }

        return resolved;
    }

    private static float ParseFloat(string text, string path, int lineNumber)
    {
        if (!float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float value))
        {
            throw Error(path, lineNumber, "Invalid number '" + text + "'.");
        }

        return value;
    }

    private static void RequireCount(string[] parts, int count, string path, int lineNumber)
    {
        if (parts.Length != count)
        {
            throw Error(path, lineNumber, parts[0] + " requires exactly three values.");
        }
    }

    private static void Copy3(List<float> source, int sourceOffset, float[] target, int targetOffset)
    {
        target[targetOffset] = source[sourceOffset];
        target[targetOffset + 1] = source[sourceOffset + 1];
        target[targetOffset + 2] = source[sourceOffset + 2];
    }

    private static void AddNormal(double[] normals, int offset, double x, double y, double z)
    {
        normals[offset] += x;
        normals[offset + 1] += y;
        normals[offset + 2] += z;
    }

    private static AssetImportException Error(string path, int lineNumber, string message)
    {
        return new AssetImportException(
            "Mesh '" + path + "' line " + lineNumber + ": " + message);
    }

    private readonly record struct FaceVertex(int PositionIndex, int TexCoordIndex, int NormalIndex);
}
