using LuauEngine.Scene;
using ModelContextProtocol;

namespace LuauEngine.Mcp.Scenes;

public static class SceneFileStore
{
    public static SceneDocument Load(string scenePath)
    {
        if (!File.Exists(scenePath))
        {
            throw new McpException("Scene file '" + scenePath + "' does not exist.");
        }

        string json = ReadText(scenePath);
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new McpException("Scene file '" + scenePath + "' is empty.");
        }

        try
        {
            return SceneSerializer.Deserialize(json);
        }
        catch (SceneSerializationException exception)
        {
            throw new McpException("Scene file '" + scenePath + "' is invalid: " + exception.Message, exception);
        }
    }

    public static void Save(string scenePath, SceneDocument document)
    {
        string json;
        try
        {
            json = SceneSerializer.Serialize(document);
        }
        catch (SceneSerializationException exception)
        {
            throw new McpException("Scene would be invalid: " + exception.Message, exception);
        }

        try
        {
            string? directory = Path.GetDirectoryName(scenePath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            File.WriteAllText(scenePath, json);
        }
        catch (IOException exception)
        {
            throw new McpException("Could not write scene '" + scenePath + "': " + exception.Message, exception);
        }
        catch (UnauthorizedAccessException exception)
        {
            throw new McpException("Could not write scene '" + scenePath + "': " + exception.Message, exception);
        }
    }

    private static string ReadText(string scenePath)
    {
        try
        {
            return File.ReadAllText(scenePath);
        }
        catch (IOException exception)
        {
            throw new McpException("Could not read scene '" + scenePath + "': " + exception.Message, exception);
        }
        catch (UnauthorizedAccessException exception)
        {
            throw new McpException("Could not read scene '" + scenePath + "': " + exception.Message, exception);
        }
    }
}
