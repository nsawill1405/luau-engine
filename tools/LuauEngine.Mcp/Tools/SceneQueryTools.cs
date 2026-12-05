using System.ComponentModel;
using LuauEngine.Mcp.Scenes;
using LuauEngine.Mcp.Views;
using LuauEngine.Mcp.Workspace;
using LuauEngine.Scene;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace LuauEngine.Mcp.Tools;

[McpServerToolType]
public static class SceneQueryTools
{
    private static readonly HashSet<string> SkippedDirectoryNames = new(StringComparer.Ordinal)
    {
        "bin",
        "obj",
        ".git",
        "artifacts"
    };

    [McpServerTool(Name = "list_scenes", ReadOnly = true)]
    [Description(
        "Lists .scene files under the workspace root as root-relative paths. " +
        "Skips bin, obj, .git and artifacts.")]
    public static IReadOnlyList<string> ListScenes(WorkspaceRoot root)
    {
        List<string> scenePaths = new();
        CollectScenes(root, root.FullPath, scenePaths);
        scenePaths.Sort(StringComparer.Ordinal);
        return scenePaths;
    }

    [McpServerTool(Name = "read_scene", ReadOnly = true)]
    [Description(
        "Reads a scene and returns its objects in document order " +
        "with ids, names, parent ids and component fields.")]
    public static SceneView ReadScene(
        WorkspaceRoot root,
        [Description("Root-relative path of the .scene file.")] string path)
    {
        string scenePath = root.ResolveScene(path);
        SceneDocument document = SceneFileStore.Load(scenePath);
        return SceneViewBuilder.Build(root.ToRelative(scenePath), document);
    }

    [McpServerTool(Name = "validate_scene", ReadOnly = true)]
    [Description(
        "Checks that a scene file parses and passes scene validation. " +
        "Returns valid and the error when it does not.")]
    public static ValidationResult ValidateScene(
        WorkspaceRoot root,
        [Description("Root-relative path of the .scene file.")] string path)
    {
        string scenePath = root.ResolveScene(path);
        try
        {
            SceneFileStore.Load(scenePath);
        }
        catch (McpException exception)
        {
            return new ValidationResult(false, exception.Message);
        }

        return new ValidationResult(true, null);
    }

    private static void CollectScenes(WorkspaceRoot root, string directory, List<string> scenePaths)
    {
        foreach (string filePath in Directory.EnumerateFiles(directory, "*" + WorkspaceRoot.SceneExtension))
        {
            scenePaths.Add(root.ToRelative(filePath));
        }

        foreach (string childDirectory in Directory.EnumerateDirectories(directory))
        {
            string directoryName = Path.GetFileName(childDirectory);
            if (SkippedDirectoryNames.Contains(directoryName))
            {
                continue;
            }

            CollectScenes(root, childDirectory, scenePaths);
        }
    }
}
