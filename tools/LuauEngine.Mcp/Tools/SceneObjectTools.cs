using System.ComponentModel;
using LuauEngine.Editor.Core.Models;
using LuauEngine.Mcp.Scenes;
using LuauEngine.Mcp.Views;
using LuauEngine.Mcp.Workspace;
using LuauEngine.Scene;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace LuauEngine.Mcp.Tools;

[McpServerToolType]
public static class SceneObjectTools
{
    [McpServerTool(Name = "add_object")]
    [Description(
        "Adds an object with a Transform and the component for its kind, like the editor's add buttons. " +
        "Returns the new id.")]
    public static AddedObjectResult AddObject(
        WorkspaceRoot root,
        [Description("Root-relative path of the .scene file.")] string path,
        [Description("Name of the new object.")] string name,
        [Description("One of: " + ObjectKindNames.Allowed + ".")] string kind,
        [Description("Id of the parent object, or omit for a top-level object.")] string? parentId = null)
    {
        string scenePath = root.ResolveScene(path);
        RequireName(name);
        SceneNodeKind nodeKind = ObjectKindNames.Parse(kind);
        SceneDocument document = SceneFileStore.Load(scenePath);

        SceneObjectId? parent = null;
        if (parentId is not null)
        {
            parent = SceneObjectLookup.Require(document, parentId).Id;
        }

        SceneObject sceneObject = document.CreateObject(name, parent);
        sceneObject.AddComponent(new TransformComponent());
        EngineComponent? kindComponent = SceneNodeKinds.CreateKindComponent(nodeKind);
        if (kindComponent is not null)
        {
            sceneObject.AddComponent(kindComponent);
        }

        SceneFileStore.Save(scenePath, document);
        return new AddedObjectResult(sceneObject.Id.Value.ToString());
    }

    [McpServerTool(Name = "remove_object", Destructive = true)]
    [Description("Removes an object and all of its descendants. Returns how many objects were removed.")]
    public static RemovedObjectsResult RemoveObject(
        WorkspaceRoot root,
        [Description("Root-relative path of the .scene file.")] string path,
        [Description("Id of the object to remove.")] string id)
    {
        string scenePath = root.ResolveScene(path);
        SceneDocument document = SceneFileStore.Load(scenePath);
        SceneObject sceneObject = SceneObjectLookup.Require(document, id);

        int removedCount = document.RemoveObject(sceneObject.Id);
        SceneFileStore.Save(scenePath, document);
        return new RemovedObjectsResult(removedCount);
    }

    [McpServerTool(Name = "rename_object")]
    [Description("Renames an object. Blank names are rejected.")]
    public static SceneObjectView RenameObject(
        WorkspaceRoot root,
        [Description("Root-relative path of the .scene file.")] string path,
        [Description("Id of the object to rename.")] string id,
        [Description("New name.")] string name)
    {
        string scenePath = root.ResolveScene(path);
        RequireName(name);
        SceneDocument document = SceneFileStore.Load(scenePath);
        SceneObject sceneObject = SceneObjectLookup.Require(document, id);

        sceneObject.Name = name;
        SceneFileStore.Save(scenePath, document);
        return SceneViewBuilder.BuildObject(sceneObject);
    }

    private static void RequireName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new McpException("Object names cannot be blank.");
        }
    }
}
