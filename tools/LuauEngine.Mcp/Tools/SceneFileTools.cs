using System.ComponentModel;
using LuauEngine.Editor.Core.Services;
using LuauEngine.Mcp.Scenes;
using LuauEngine.Mcp.Views;
using LuauEngine.Mcp.Workspace;
using LuauEngine.Scene;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace LuauEngine.Mcp.Tools;

[McpServerToolType]
public static class SceneFileTools
{
    [McpServerTool(Name = "create_scene")]
    [Description("Creates a new .scene file. Fails if the file already exists.")]
    public static CreatedSceneResult CreateScene(
        WorkspaceRoot root,
        [Description("Root-relative path of the new .scene file.")] string path,
        [Description(
            "True to start with the editor's starter objects (camera, sun, ground, player, HUD); " +
            "false for an empty scene.")]
        bool withStarterObjects)
    {
        string scenePath = root.ResolveScene(path);
        if (File.Exists(scenePath))
        {
            throw new McpException("Scene file '" + path + "' already exists.");
        }

        SceneDocument document = new();
        if (withStarterObjects)
        {
            document = StarterSceneFactory.Create();
        }

        SceneFileStore.Save(scenePath, document);
        return new CreatedSceneResult(root.ToRelative(scenePath), document.Objects.Count);
    }
}
